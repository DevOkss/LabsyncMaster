using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace LabsyncMaster
{
    public static class MasterEnv
    {
        public const string DefaultFileName = "labsync-master.env";

        private static readonly object SyncRoot = new object();
        private static Dictionary<string, string> _values;
        private static string _loadedPath;

        public static string FilePath
        {
            get
            {
                var directory = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(directory))
                {
                    directory = Directory.GetCurrentDirectory();
                }

                return Path.Combine(directory, DefaultFileName);
            }
        }

        public static bool IsLoaded
        {
            get
            {
                lock (SyncRoot)
                {
                    return _loadedPath != null;
                }
            }
        }

        public static bool HasValues
        {
            get
            {
                lock (SyncRoot)
                {
                    return _values != null && _values.Count > 0;
                }
            }
        }

        public static string LoadedPath
        {
            get
            {
                lock (SyncRoot)
                {
                    return _loadedPath;
                }
            }
        }

        public static void Load()
        {
            Load(FilePath);
        }

        public static void Load(string path)
        {
            lock (SyncRoot)
            {
                _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _loadedPath = null;

                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    return;
                }

                _loadedPath = path;

                foreach (var line in ReadLinesSafe(path))
                {
                    var trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal) || trimmed.StartsWith(";", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var separator = trimmed.IndexOf('=');
                    if (separator <= 0)
                    {
                        continue;
                    }

                    var key = trimmed.Substring(0, separator).Trim();
                    var value = trimmed.Substring(separator + 1).Trim();

                    if (key.Length == 0)
                    {
                        continue;
                    }

                    if (value.Length >= 2 && value.StartsWith("\"", StringComparison.Ordinal) && value.EndsWith("\"", StringComparison.Ordinal))
                    {
                        value = value.Substring(1, value.Length - 2);
                    }
                    else if (value.Length >= 2 && value.StartsWith("'", StringComparison.Ordinal) && value.EndsWith("'", StringComparison.Ordinal))
                    {
                        value = value.Substring(1, value.Length - 2);
                    }

                    _values[key] = value;
                }
            }
        }

        public static string Get(string key, string fallback = null)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return fallback;
            }

            string processValue = null;
            try
            {
                processValue = Environment.GetEnvironmentVariable(key);
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(processValue))
            {
                return processValue.Trim();
            }

            lock (SyncRoot)
            {
                if (_values == null)
                {
                    Load();
                }

                string value;
                if (_values.TryGetValue(key, out value) && !string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            try
            {
                var configured = ConfigurationManager.AppSettings[key];
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return configured.Trim();
                }
            }
            catch
            {
            }

            return fallback;
        }

        public static bool GetBool(string key, bool fallback)
        {
            var raw = Get(key, null);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return fallback;
            }

            raw = raw.Trim().ToLowerInvariant();
            if (raw == "1" || raw == "true" || raw == "yes" || raw == "on")
            {
                return true;
            }

            if (raw == "0" || raw == "false" || raw == "no" || raw == "off")
            {
                return false;
            }

            return fallback;
        }

        public static int GetInt(string key, int fallback)
        {
            var raw = Get(key, null);
            int value;
            if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }

            return fallback;
        }

        private static IEnumerable<string> ReadLinesSafe(string path)
        {
            try
            {
                return File.ReadAllLines(path);
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }
    }

    public static class MasterConfig
    {
        public const string DefaultServerBaseUrl = "http://localhost:8003";
        public const string DefaultGitHubOwner = "DevOkss";
        public const string DefaultGitHubRepo = "LabsyncMaster";
        public const string DefaultGitHubApiBase = "https://api.github.com";

        public static string ServerBaseUrl
        {
            get
            {
                var value = MasterEnv.Get("ServerBaseUrl", DefaultServerBaseUrl);
                if (string.IsNullOrWhiteSpace(value))
                {
                    value = DefaultServerBaseUrl;
                }

                return value.Trim().TrimEnd('/');
            }
        }

        public static string GitHubOwner
        {
            get
            {
                var value = MasterEnv.Get("GitHubOwner", DefaultGitHubOwner);
                return string.IsNullOrWhiteSpace(value) ? DefaultGitHubOwner : value.Trim();
            }
        }

        public static string GitHubRepo
        {
            get
            {
                var value = MasterEnv.Get("GitHubRepo", DefaultGitHubRepo);
                return string.IsNullOrWhiteSpace(value) ? DefaultGitHubRepo : value.Trim();
            }
        }

        public static string GitHubToken
        {
            get { return MasterEnv.Get("GitHubToken", string.Empty) ?? string.Empty; }
        }

        public static string GitHubApiBase
        {
            get
            {
                var value = MasterEnv.Get("GitHubApiBase", DefaultGitHubApiBase);
                return string.IsNullOrWhiteSpace(value) ? DefaultGitHubApiBase : value.Trim().TrimEnd('/');
            }
        }

        public static bool UpdateCheckOnStartup
        {
            get { return MasterEnv.GetBool("UpdateCheckOnStartup", true); }
        }

        public static int UpdateCheckIntervalHours
        {
            get { return Math.Max(1, MasterEnv.GetInt("UpdateCheckIntervalHours", 6)); }
        }

        public static string Version
        {
            get
            {
                var configured = MasterEnv.Get("MasterVersion", null);
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return configured.Trim();
                }

                return AssemblyVersion;
            }
        }

        public static string AssemblyVersion
        {
            get
            {
                try
                {
                    var version = Assembly.GetExecutingAssembly().GetName().Version;
                    return version == null ? "1.0.0" : version.ToString(3);
                }
                catch
                {
                    return "1.0.0";
                }
            }
        }

        public static string EnvFilePath
        {
            get { return MasterEnv.FilePath; }
        }
    }
}
