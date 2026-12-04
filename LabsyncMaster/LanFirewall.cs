using System;
using System.ComponentModel;
using System.Diagnostics;

namespace LabsyncMaster
{
    public static class LanFirewall
    {
        public static string RuleName(int port)
        {
            return "LABSYNC Master PC " + port;
        }

        public static bool IsRulePresent(int port)
        {
            var output = RunNetsh(
                "advfirewall firewall show rule name=\"" + RuleName(port) + "\"",
                elevate: false);
            return output != null && output.IndexOf("Rule Name:", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool EnsureRule(int port)
        {
            if (IsRulePresent(port))
            {
                return true;
            }

            var args = "advfirewall firewall add rule name=\"" + RuleName(port) + "\" " +
                       "dir=in action=allow protocol=TCP localport=" + port + " profile=any";
            RunNetsh(args, elevate: true);
            return IsRulePresent(port);
        }

        private static string RunNetsh(string arguments, bool elevate)
        {
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = arguments,
                    UseShellExecute = elevate,
                    CreateNoWindow = !elevate,
                    WindowStyle = elevate ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal,
                    RedirectStandardOutput = !elevate,
                    RedirectStandardError = !elevate,
                    Verb = elevate ? "runas" : string.Empty,
                };

                using (var process = Process.Start(start))
                {
                    if (process == null)
                    {
                        return null;
                    }

                    if (elevate)
                    {
                        if (!process.WaitForExit(20000))
                        {
                            return null;
                        }
                        return process.ExitCode == 0 ? "ok" : null;
                    }

                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(10000);
                    return output;
                }
            }
            catch (Win32Exception)
            {
                return null;
            }
            catch
            {
                return null;
            }
        }
    }
}
