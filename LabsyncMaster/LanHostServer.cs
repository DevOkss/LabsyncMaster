using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using labsync_lan;
using Newtonsoft.Json;

namespace LabsyncMaster
{
    public sealed class LanScreenFrame
    {
        public string ClientId { get; set; }
        public byte[] Jpeg { get; set; }
        public DateTime AtUtc { get; set; }
    }

    public class LanHostServer : IDisposable
    {
        private readonly int _port;
        private readonly byte[] _key;
        private readonly ConcurrentDictionary<string, ClientConnection> _clients =
            new ConcurrentDictionary<string, ClientConnection>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, string> _screenStreams =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly object _stateSync = new object();

        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private bool _running;

        public event Action ClientsChanged;
        public event Action<string> Log;
        public event Action<LanCommandResult> CommandCompleted;
        public event Action<LanScreenFrame> ScreenFrame;

        public int Port => _port;

        public bool IsRunning
        {
            get
            {
                lock (_stateSync)
                {
                    return _running;
                }
            }
        }

        public LanHostServer(int port, byte[] key)
        {
            if (key == null || key.Length < 16)
            {
                throw new InvalidOperationException("LAN shared secret is missing or invalid.");
            }
            if (port < 1 || port > 65535)
            {
                throw new InvalidOperationException("LAN port is invalid.");
            }

            _port = port;
            _key = key;
        }

        public void Start()
        {
            lock (_stateSync)
            {
                if (_running)
                {
                    return;
                }

                var listener = new TcpListener(IPAddress.Any, _port);
                listener.Start();
                var cts = new CancellationTokenSource();

                _listener = listener;
                _cts = cts;
                _running = true;

                Task.Run(() => AcceptLoopAsync(listener, cts.Token));
                Task.Run(() => MonitorClientsAsync(cts.Token));

                Log?.Invoke("Master PC listening on port " + _port + ".");
            }
        }

        public void Stop()
        {
            CancellationTokenSource cts;
            TcpListener listener;
            List<ClientConnection> clients;

            lock (_stateSync)
            {
                if (!_running)
                {
                    return;
                }

                _running = false;
                cts = _cts;
                listener = _listener;
                _cts = null;
                _listener = null;
                clients = _clients.Values.ToList();
                _clients.Clear();
                _screenStreams.Clear();
            }

            try { cts?.Cancel(); } catch { }
            try { listener?.Stop(); } catch { }
            foreach (var client in clients)
            {
                client.Close();
            }

            Log?.Invoke("Master PC listener stopped.");
            RaiseClientsChanged();
        }

        public async Task<LanBulkResult> SendBulkCommandAsync(string type, string payload, ISet<string> clientIds = null)
        {
            var commandType = (type ?? string.Empty).Trim().ToLowerInvariant();
            if (!LanCommands.IsAllowed(commandType))
            {
                throw new InvalidOperationException("Unsupported LAN command.");
            }

            var commandId = Guid.NewGuid().ToString("N");
            var clients = _clients.Values
                .Where(c => clientIds == null
                    || (c.Info?.ClientId != null && clientIds.Contains(c.Info.ClientId)))
                .ToList();
            var result = new LanBulkResult();

            foreach (var client in clients)
            {
                var message = new LanMessage
                {
                    Type = LanMessageType.Command,
                    CommandId = commandId,
                    CommandType = commandType,
                    Payload = payload,
                };

                try
                {
                    await client.SendAsync(message, CancellationToken.None);
                    result.Sent++;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    Log?.Invoke("Failed to send LAN command to " + client.DisplayName + ": " + ex.Message);
                    client.Close();
                }
            }

            result.Message = result.Sent == 0
                ? "No target PCs were available."
                : "Command sent to " + result.Sent + " PC(s)" +
                  (result.Failed > 0 ? "; " + result.Failed + " failed." : ".");

            return result;
        }

        public async Task<string> StartScreenStreamAsync(string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return null;
            }

            ClientConnection client;
            if (!_clients.TryGetValue(clientId, out client))
            {
                return null;
            }

            var streamId = Guid.NewGuid().ToString("N");
            _screenStreams[clientId] = streamId;
            var message = new LanMessage
            {
                Type = LanMessageType.ScreenStart,
                TransferId = streamId,
            };

            try
            {
                await client.SendAsync(message, CancellationToken.None);
                return streamId;
            }
            catch (Exception ex)
            {
                string ignored;
                _screenStreams.TryRemove(clientId, out ignored);
                Log?.Invoke("Failed to start screen view for " + client.DisplayName + ": " + ex.Message);
                client.Close();
                return null;
            }
        }

        public async Task StopScreenStreamAsync(string clientId, string streamId)
        {
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return;
            }

            string active;
            if (!_screenStreams.TryGetValue(clientId, out active))
            {
                return;
            }
            if (!string.IsNullOrEmpty(streamId)
                && !string.Equals(active, streamId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _screenStreams.TryRemove(clientId, out active);

            ClientConnection client;
            if (!_clients.TryGetValue(clientId, out client))
            {
                return;
            }

            client.ResetScreenFrame();
            try
            {
                await client.SendAsync(new LanMessage
                {
                    Type = LanMessageType.ScreenStop,
                    TransferId = streamId,
                }, CancellationToken.None);
            }
            catch
            {
            }
        }

        public async Task<LanBulkResult> SendFileAsync(
            string filePath,
            ISet<string> clientIds,
            Action<long> progress,
            CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("No file was selected.", nameof(filePath));
            }

            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
            {
                throw new FileNotFoundException("The selected file no longer exists.", filePath);
            }

            var totalBytes = fileInfo.Length;
            var chunkTotal = LanMedia.ChunkCount(totalBytes);
            if (totalBytes > LanMedia.MaxFileBytes || chunkTotal < 0)
            {
                throw new InvalidOperationException("The file is too large to share.");
            }

            var clients = _clients.Values
                .Where(c => clientIds == null
                    || (c.Info?.ClientId != null && clientIds.Contains(c.Info.ClientId)))
                .ToList();

            var result = new LanBulkResult();
            var fileName = Path.GetFileName(filePath);
            var buffer = new byte[LanMedia.ChunkBytes];
            long sentBytesOverall = 0;

            foreach (var client in clients)
            {
                token.ThrowIfCancellationRequested();

                var transferId = Guid.NewGuid().ToString("N");
                FileStream stream = null;
                SHA256 hash = null;
                try
                {
                    stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (stream.Length != totalBytes)
                    {
                        throw new IOException("The file changed while sharing.");
                    }
                    hash = SHA256.Create();

                    await client.SendAsync(new LanMessage
                    {
                        Type = LanMessageType.FileBegin,
                        TransferId = transferId,
                        FileName = fileName,
                        FileSize = totalBytes,
                        ChunkTotal = chunkTotal,
                    }, token);

                    var index = 0;
                    long clientBytes = 0;
                    while (index < chunkTotal)
                    {
                        token.ThrowIfCancellationRequested();
                        var read = await stream.ReadAsync(buffer, 0, buffer.Length, token);
                        if (read <= 0)
                        {
                            throw new IOException("The file changed while sharing.");
                        }

                        hash.TransformBlock(buffer, 0, read, null, 0);
                        await client.SendAsync(new LanMessage
                        {
                            Type = LanMessageType.FileChunk,
                            TransferId = transferId,
                            ChunkIndex = index,
                            ChunkTotal = chunkTotal,
                            Payload = Convert.ToBase64String(buffer, 0, read),
                        }, token);

                        index++;
                        clientBytes += read;
                        sentBytesOverall += read;
                        if (progress != null)
                        {
                            try { progress(sentBytesOverall); } catch { }
                        }
                    }

                    if (clientBytes != totalBytes)
                    {
                        throw new IOException("The file changed while sharing.");
                    }

                    hash.TransformFinalBlock(new byte[0], 0, 0);
                    await client.SendAsync(new LanMessage
                    {
                        Type = LanMessageType.FileEnd,
                        TransferId = transferId,
                        ChunkTotal = chunkTotal,
                        Sha256 = LanMedia.ToHex(hash.Hash),
                    }, token);

                    result.Sent++;
                }
                catch (OperationCanceledException)
                {
                    await TrySendFileCancelAsync(client, transferId);
                    throw;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    Log?.Invoke("Failed to send file to " + client.DisplayName + ": " + ex.Message);
                    client.Close();
                }
                finally
                {
                    try { stream?.Dispose(); } catch { }
                    try { hash?.Dispose(); } catch { }
                }
            }

            result.Message = result.Sent == 0
                ? (result.Failed > 0 ? "No PC received the file." : "No target PCs were available.")
                : "File sent to " + result.Sent + " PC(s)" +
                  (result.Failed > 0 ? "; " + result.Failed + " failed." : ".");
            return result;
        }

        private static async Task TrySendFileCancelAsync(ClientConnection client, string transferId)
        {
            try
            {
                await client.SendAsync(new LanMessage
                {
                    Type = LanMessageType.FileCancel,
                    TransferId = transferId,
                }, CancellationToken.None);
            }
            catch
            {
            }
        }

        public List<LanClientInfo> GetClients()
        {
            return _clients.Values
                .Select(c => c.Info)
                .Where(i => i != null)
                .Select(i => new LanClientInfo
                {
                    ClientId = i.ClientId,
                    Hostname = i.Hostname,
                    LaboratoryCode = i.LaboratoryCode,
                    UnitNumber = i.UnitNumber,
                    Version = i.Version,
                    LockState = i.LockState,
                    AgentStatus = i.AgentStatus,
                    ConnectedUtc = i.ConnectedUtc,
                    LastSeenUtc = i.LastSeenUtc,
                })
                .OrderBy(i => i.LaboratoryCode)
                .ThenBy(i => i.UnitNumber)
                .ThenBy(i => i.Hostname)
                .ToList();
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcp;
                try
                {
                    tcp = await listener.AcceptTcpClientAsync();
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                    continue;
                }

                _ = Task.Run(() => HandleClientAsync(tcp, token));
            }
        }

        private async Task HandleClientAsync(TcpClient tcp, CancellationToken token)
        {
            ClientConnection connection = null;
            string clientId = null;
            string hostname = null;

            try
            {
                tcp.NoDelay = true;
                connection = new ClientConnection(tcp, _key);
                var hello = await connection.ReadAsync(10000, token);
                if (hello == null || !string.Equals(hello.Type, LanMessageType.Hello, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Missing LAN hello message.");
                }

                clientId = NormalizeClientId(hello);
                hostname = hello.Hostname ?? clientId;

                connection.Info = new LanClientInfo
                {
                    ClientId = clientId,
                    Hostname = hostname,
                    LaboratoryCode = hello.LaboratoryCode,
                    UnitNumber = hello.UnitNumber,
                    Version = hello.Version,
                    LockState = hello.LockState,
                    AgentStatus = hello.AgentStatus,
                    ConnectedUtc = DateTime.UtcNow,
                    LastSeenUtc = DateTime.UtcNow,
                };
                connection.Touch();

                ClientConnection old;
                if (_clients.TryRemove(clientId, out old))
                {
                    old.Close();
                    Log?.Invoke("Replacing previous LAN connection for " + clientId + ".");
                }
                _clients[clientId] = connection;
                RaiseClientsChanged();

                var welcome = new LanMessage
                {
                    Type = LanMessageType.Welcome,
                    ClientId = "master",
                    Hostname = Environment.MachineName,
                    Version = typeof(LanHostServer).Assembly.GetName().Version.ToString(),
                    Message = "Connected to the LABSYNC Master PC.",
                    SentUtc = DateTime.UtcNow,
                };
                await connection.SendAsync(welcome, token);

                Log?.Invoke("LAN client connected: " + connection.DisplayName + " (" + clientId + ").");

                while (!token.IsCancellationRequested)
                {
                    var message = await connection.ReadAsync(token);
                    if (message == null)
                    {
                        break;
                    }
                    connection.Touch();
                    await HandleClientMessageAsync(connection, message, token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Log?.Invoke("LAN client " + (hostname ?? "unknown") + " disconnected: " + ex.Message);
                }
            }
            finally
            {
                if (connection != null)
                {
                    ClientConnection current;
                    if (clientId != null && _clients.TryGetValue(clientId, out current) && ReferenceEquals(current, connection))
                    {
                        _clients.TryRemove(clientId, out _);
                        string ignored;
                        _screenStreams.TryRemove(clientId, out ignored);
                    }
                    connection.Dispose();
                    RaiseClientsChanged();
                    if (clientId != null)
                    {
                        Log?.Invoke("LAN client disconnected: " + clientId + ".");
                    }
                }
            }
        }

        private async Task HandleClientMessageAsync(ClientConnection connection, LanMessage message, CancellationToken token)
        {
            if (string.Equals(message.Type, LanMessageType.Status, StringComparison.OrdinalIgnoreCase))
            {
                var info = connection.Info;
                if (info == null)
                {
                    return;
                }

                info.LockState = message.LockState ?? info.LockState;
                info.AgentStatus = message.AgentStatus ?? info.AgentStatus;
                info.LaboratoryCode = message.LaboratoryCode ?? info.LaboratoryCode;
                info.UnitNumber = message.UnitNumber ?? info.UnitNumber;
                info.Version = message.Version ?? info.Version;
                info.LastSeenUtc = DateTime.UtcNow;
                connection.Touch();
                RaiseClientsChanged();
                return;
            }

            if (string.Equals(message.Type, LanMessageType.Result, StringComparison.OrdinalIgnoreCase))
            {
                var info = connection.Info;
                var commandType = message.CommandType ?? string.Empty;
                if ((commandType == "lock" || commandType == "unlock") && info != null)
                {
                    info.LockState = commandType == "lock" ? "locked" : "unlocked";
                }

                var result = new LanCommandResult
                {
                    CommandId = message.CommandId,
                    CommandType = commandType,
                    TargetId = info?.ClientId,
                    TargetName = info?.DisplayName ?? connection.DisplayName,
                    Status = message.Status ?? "unknown",
                    Result = message.Result,
                    AtUtc = DateTime.UtcNow,
                };
                RaiseCommandCompleted(result);
                return;
            }

            if (string.Equals(message.Type, LanMessageType.ScreenFrame, StringComparison.OrdinalIgnoreCase))
            {
                HandleScreenFrame(connection, message);
                return;
            }

            if (string.Equals(message.Type, LanMessageType.Ping, StringComparison.OrdinalIgnoreCase))
            {
                var pong = new LanMessage { Type = LanMessageType.Pong, SentUtc = DateTime.UtcNow };
                await connection.SendAsync(pong, token);
            }
        }

        private void HandleScreenFrame(ClientConnection connection, LanMessage message)
        {
            var clientId = connection.Info?.ClientId;
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return;
            }

            string activeStream;
            if (!_screenStreams.TryGetValue(clientId, out activeStream))
            {
                return;
            }

            var streamId = (message.TransferId ?? string.Empty).Trim();
            if (!string.Equals(streamId, activeStream, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var total = message.ChunkTotal ?? 0;
            var index = message.ChunkIndex ?? -1;
            var frameId = message.FrameId ?? 0;
            if (total <= 0 || total > LanMedia.MaxChunksPerTransfer || index < 0 || index >= total)
            {
                connection.ResetScreenFrame();
                return;
            }

            byte[] data;
            try
            {
                var payload = message.Payload ?? string.Empty;
                if (payload.Length == 0)
                {
                    connection.ResetScreenFrame();
                    return;
                }
                data = Convert.FromBase64String(payload);
            }
            catch (FormatException)
            {
                connection.ResetScreenFrame();
                return;
            }

            if (data.Length == 0 || data.Length > LanMedia.ChunkBytes)
            {
                connection.ResetScreenFrame();
                return;
            }

            if (index == 0)
            {
                connection.ResetScreenFrame();
                connection.Screen = new ScreenAssembly
                {
                    StreamId = streamId,
                    FrameId = frameId,
                    ExpectedIndex = 0,
                    ChunkTotal = total,
                    Buffer = new MemoryStream(),
                };
            }

            var assembly = connection.Screen;
            if (assembly == null
                || !string.Equals(assembly.StreamId, streamId, StringComparison.OrdinalIgnoreCase)
                || assembly.FrameId != frameId
                || assembly.ExpectedIndex != index
                || assembly.ChunkTotal != total)
            {
                connection.ResetScreenFrame();
                return;
            }

            if (assembly.Buffer.Length + data.Length > LanMedia.MaxScreenFrameBytes)
            {
                connection.ResetScreenFrame();
                return;
            }

            assembly.Buffer.Write(data, 0, data.Length);
            assembly.ExpectedIndex++;

            if (assembly.ExpectedIndex >= assembly.ChunkTotal)
            {
                var frameBytes = assembly.Buffer.ToArray();
                connection.ResetScreenFrame();
                RaiseScreenFrame(new LanScreenFrame
                {
                    ClientId = clientId,
                    Jpeg = frameBytes,
                    AtUtc = DateTime.UtcNow,
                });
            }
        }

        private void RaiseScreenFrame(LanScreenFrame frame)
        {
            try
            {
                ScreenFrame?.Invoke(frame);
            }
            catch
            {
            }
        }

        private async Task MonitorClientsAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(10000, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                var cutoff = DateTime.UtcNow.AddSeconds(-30);
                foreach (var pair in _clients.ToArray())
                {
                    if (pair.Value.LastSeenUtc < cutoff)
                    {
                        Log?.Invoke("LAN client timed out: " + pair.Value.DisplayName + ".");
                        pair.Value.Close();
                    }
                }
            }
        }

        private static string NormalizeClientId(LanMessage hello)
        {
            if (!string.IsNullOrWhiteSpace(hello.ClientId))
            {
                return hello.ClientId.Trim();
            }
            if (!string.IsNullOrWhiteSpace(hello.Hostname))
            {
                return hello.Hostname.Trim();
            }
            return Guid.NewGuid().ToString("N");
        }

        private void RaiseClientsChanged()
        {
            try
            {
                ClientsChanged?.Invoke();
            }
            catch
            {
            }
        }

        private void RaiseCommandCompleted(LanCommandResult result)
        {
            try
            {
                CommandCompleted?.Invoke(result);
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private sealed class ScreenAssembly
        {
            public string StreamId;
            public long FrameId;
            public int ExpectedIndex;
            public int ChunkTotal;
            public MemoryStream Buffer;
        }

        private sealed class ClientConnection : IDisposable
        {
            private readonly TcpClient _tcp;
            private readonly StreamReader _reader;
            private readonly StreamWriter _writer;
            private readonly SemaphoreSlim _writeGate = new SemaphoreSlim(1, 1);
            private readonly byte[] _key;

            public LanClientInfo Info { get; set; }
            public DateTime LastSeenUtc { get; private set; }
            public ScreenAssembly Screen { get; set; }

            public string DisplayName => Info?.DisplayName ?? "Unknown PC";

            public void ResetScreenFrame()
            {
                var screen = Screen;
                Screen = null;
                try { screen?.Buffer?.Dispose(); } catch { }
            }

            public ClientConnection(TcpClient tcp, byte[] key)
            {
                _tcp = tcp;
                _key = key;
                var stream = tcp.GetStream();
                _reader = new StreamReader(stream);
                _writer = new StreamWriter(stream) { AutoFlush = true };
            }

            public void Touch()
            {
                LastSeenUtc = DateTime.UtcNow;
            }

            public async Task<LanMessage> ReadAsync(int timeoutMs, CancellationToken token)
            {
                var read = _reader.ReadLineAsync();
                var delay = Task.Delay(timeoutMs, token);
                var completed = await Task.WhenAny(read, delay);
                if (!ReferenceEquals(completed, read))
                {
                    if (token.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(token);
                    }
                    throw new TimeoutException("Timed out waiting for LAN client hello.");
                }
                return Parse(await read);
            }

            public async Task<LanMessage> ReadAsync(CancellationToken token)
            {
                var line = await _reader.ReadLineAsync();
                if (line == null)
                {
                    return null;
                }
                if (line.Length > LanCrypto.MaxWireBytes)
                {
                    throw new InvalidDataException("LAN message is too large.");
                }
                return Parse(line);
            }

            public async Task SendAsync(LanMessage message, CancellationToken token)
            {
                message.SentUtc = DateTime.UtcNow;
                var wire = LanCrypto.Encrypt(JsonConvert.SerializeObject(message), _key);

                await _writeGate.WaitAsync(token);
                try
                {
                    await _writer.WriteLineAsync(wire);
                    await _writer.FlushAsync();
                }
                finally
                {
                    _writeGate.Release();
                }
            }

            private LanMessage Parse(string line)
            {
                if (string.IsNullOrWhiteSpace(line) || line.Length > LanCrypto.MaxWireBytes)
                {
                    throw new InvalidDataException("Invalid LAN message.");
                }

                string json;
                if (!LanCrypto.TryDecrypt(line, _key, out json))
                {
                    throw new InvalidDataException("LAN authentication failed.");
                }

                var message = JsonConvert.DeserializeObject<LanMessage>(json);
                if (message == null)
                {
                    throw new InvalidDataException("Invalid LAN payload.");
                }
                return message;
            }

            public void Close()
            {
                try { _tcp.Close(); } catch { }
            }

            public void Dispose()
            {
                ResetScreenFrame();
                Close();
                try { _reader.Dispose(); } catch { }
                try { _writer.Dispose(); } catch { }
            }
        }
    }
}
