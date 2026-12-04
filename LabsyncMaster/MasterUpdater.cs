using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace LabsyncMaster
{
    public class MasterUpdateInfo
    {
        public string Version { get; set; }
        public string AssetApiUrl { get; set; }
        public string AssetName { get; set; }
        public string ReleaseNotes { get; set; }
        public string ReleaseUrl { get; set; }
    }

    public static class MasterUpdater
    {
        public const string SelfUpdateArgument = "--selfupdate";

        private const string UpdateFolderName = "update";

        private static readonly string BaseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            UpdateFolderName);

        private static readonly string ErrorLogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC", "master-error.log");

        public static bool IsSelfUpdateMode(string[] args)
        {
            return args != null && args.Any(a =>
                string.Equals(a, SelfUpdateArgument, StringComparison.OrdinalIgnoreCase));
        }

        public static async Task<MasterUpdateInfo> CheckForUpdateAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            try
            {
                var url = MasterConfig.GitHubApiBase + "/repos/" + MasterConfig.GitHubOwner + "/" + MasterConfig.GitHubRepo + "/releases/latest";
                string json;

                using (var client = CreateClient(20, false))
                {
                    var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        return null;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        LogError("GitHub release check failed: HTTP " + (int)response.StatusCode);
                        return null;
                    }

                    json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }

                var release = JObject.Parse(json);
                var remote = ParseVersion((string)release["tag_name"]);
                if (remote == null)
                {
                    return null;
                }

                var local = ParseVersion(MasterConfig.Version);
                if (local != null && remote <= local)
                {
                    return null;
                }

                var asset = (release["assets"] as JArray)?
                    .FirstOrDefault(a => ((string)a["name"])?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true);
                if (asset == null)
                {
                    return null;
                }

                return new MasterUpdateInfo
                {
                    Version = remote.ToString(3),
                    AssetApiUrl = (string)asset["url"],
                    AssetName = (string)asset["name"],
                    ReleaseNotes = ((string)release["body"])?.Trim(),
                    ReleaseUrl = (string)release["html_url"],
                };
            }
            catch (Exception ex)
            {
                LogError("Update check failed: " + ex.Message);
                return null;
            }
        }

        public static async Task<string> DownloadAndStageAsync(MasterUpdateInfo info, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (info == null)
            {
                return null;
            }

            try
            {
                Directory.CreateDirectory(BaseDir);

                var staging = Path.Combine(BaseDir, "v" + info.Version);
                var zipPath = Path.Combine(BaseDir, info.AssetName ?? ("LabsyncMaster-" + info.Version + ".zip"));

                TryDeleteDirectory(staging);
                TryDeleteFile(zipPath);

                using (var client = CreateClient(600, true))
                {
                    using (var response = await client
                        .GetAsync(info.AssetApiUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                        .ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();

                        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var file = File.Create(zipPath))
                        {
                            await stream.CopyToAsync(file, 81920, cancellationToken).ConfigureAwait(false);
                        }
                    }
                }

                ZipFile.ExtractToDirectory(zipPath, staging);

                var stagedExe = FindExe(staging);
                if (stagedExe == null)
                {
                    LogError("Update package is missing LabsyncMaster.exe: " + staging);
                    return null;
                }

                return staging;
            }
            catch (Exception ex)
            {
                LogError("Update download failed: " + ex.Message);
                return null;
            }
        }

        public static void StartSelfUpdate(string staging, string installDirectory)
        {
            var stagedExe = FindExe(staging);
            if (stagedExe == null)
            {
                throw new InvalidOperationException("The downloaded update is missing LabsyncMaster.exe.");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = stagedExe,
                Arguments = "\"" + SelfUpdateArgument + "\" \"" + staging + "\" \"" + installDirectory + "\"",
                UseShellExecute = true,
                WorkingDirectory = staging,
            };

            Process.Start(startInfo);
        }

        public static void SelfUpdate(string staging, string installDirectory)
        {
            try
            {
                KillRunningMasterProcesses();

                if (Directory.Exists(staging))
                {
                    foreach (var file in Directory.GetFiles(staging))
                    {
                        var name = Path.GetFileName(file);
                        if (string.Equals(name, "labsync-master.env", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var destination = Path.Combine(installDirectory, name);
                        try
                        {
                            File.Copy(file, destination, true);
                        }
                        catch (Exception ex)
                        {
                            LogError("Failed to copy " + name + ": " + ex.Message);
                        }
                    }
                }

                foreach (var directory in Directory.GetDirectories(staging))
                {
                    var name = Path.GetFileName(directory);
                    var destination = Path.Combine(installDirectory, name);
                    try
                    {
                        CopyDirectory(directory, destination);
                    }
                    catch (Exception ex)
                    {
                        LogError("Failed to copy folder " + name + ": " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("Self-update failed: " + ex.Message);
            }

            try
            {
                var exe = Path.Combine(installDirectory, "LabsyncMaster.exe");
                if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exe,
                        UseShellExecute = true,
                        WorkingDirectory = installDirectory,
                    });
                }
            }
            catch (Exception ex)
            {
                LogError("Failed to relaunch Master PC after update: " + ex.Message);
            }
        }

        public static void RunSelfUpdateFromArgs(string[] args)
        {
            var staging = args.Length > 1 ? args[1] : null;
            var install = args.Length > 2 ? args[2] : AppDomain.CurrentDomain.BaseDirectory;

            if (string.IsNullOrWhiteSpace(staging) || !Directory.Exists(staging))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(install))
            {
                install = AppDomain.CurrentDomain.BaseDirectory;
            }

            SelfUpdate(staging, install);
        }

        private static string FindExe(string directory)
        {
            try
            {
                var direct = Path.Combine(directory, "LabsyncMaster.exe");
                if (File.Exists(direct))
                {
                    return direct;
                }

                return Directory.GetFiles(directory, "LabsyncMaster.exe", SearchOption.AllDirectories).FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private static void KillRunningMasterProcesses()
        {
            try
            {
                var self = Process.GetCurrentProcess().Id;
                var deadline = DateTime.UtcNow.AddSeconds(15);

                while (DateTime.UtcNow < deadline)
                {
                    var others = Process.GetProcessesByName("LabsyncMaster")
                        .Where(p => p.Id != self)
                        .ToArray();

                    if (others.Length == 0)
                    {
                        return;
                    }

                    foreach (var process in others)
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                        }
                    }

                    Thread.Sleep(1000);
                }
            }
            catch (Exception ex)
            {
                LogError("Failed to stop running Master PC processes: " + ex.Message);
            }
        }

        private static void CopyDirectory(string source, string destination)
        {
            if (!Directory.Exists(destination))
            {
                Directory.CreateDirectory(destination);
            }

            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }

            foreach (var directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }

        private static HttpClient CreateClient(int timeoutSeconds, bool acceptOctetStream)
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            client.DefaultRequestHeaders.Add("User-Agent", "LabsyncMaster");
            client.DefaultRequestHeaders.Add("Accept", acceptOctetStream ? "application/octet-stream" : "application/vnd.github+json");

            var token = MasterConfig.GitHubToken;
            if (!string.IsNullOrWhiteSpace(token))
            {
                client.DefaultRequestHeaders.Add("Authorization", "Bearer " + token);
            }

            return client;
        }

        public static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var value = text.Trim();
            if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(1);
            }

            var parts = value.Split('.');
            if (parts.Length < 2 || parts.Length > 4 || parts.Any(p => !int.TryParse(p, out _)))
            {
                return null;
            }

            if (parts.Length == 2)
            {
                value += ".0";
            }

            Version version;
            return Version.TryParse(value, out version) ? version : null;
        }

        private static void LogError(string message)
        {
            try
            {
                var directory = Path.GetDirectoryName(ErrorLogPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(ErrorLogPath,
                    "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }
    }
}
