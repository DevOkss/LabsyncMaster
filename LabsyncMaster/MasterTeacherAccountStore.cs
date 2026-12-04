using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace LabsyncMaster
{
    public static class MasterTeacherAccountStore
    {
        private static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC");

        private static readonly string AccountsPath = Path.Combine(Dir, "master-teacher-accounts.json");

        public static List<string> Load()
        {
            try
            {
                if (!File.Exists(AccountsPath))
                {
                    return new List<string>();
                }

                var accounts = JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(AccountsPath))
                    ?? new List<string>();

                return accounts
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(10)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        public static void Remember(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return;
            }

            try
            {
                var accounts = Load();
                accounts.RemoveAll(a => string.Equals(a, username.Trim(), StringComparison.OrdinalIgnoreCase));
                accounts.Insert(0, username.Trim());
                Write(accounts);
            }
            catch
            {
            }
        }

        public static void Forget(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return;
            }

            try
            {
                var accounts = Load();
                accounts.RemoveAll(a => string.Equals(a, username.Trim(), StringComparison.OrdinalIgnoreCase));
                Write(accounts);
            }
            catch
            {
            }
        }

        public static void Clear()
        {
            try
            {
                Write(new List<string>());
            }
            catch
            {
            }
        }

        private static void Write(List<string> accounts)
        {
            if (!Directory.Exists(Dir))
            {
                Directory.CreateDirectory(Dir);
            }

            var json = JsonConvert.SerializeObject(accounts.Take(10).ToList(), Formatting.Indented);
            var temp = AccountsPath + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            File.Copy(temp, AccountsPath, true);
            File.Delete(temp);
        }
    }
}
