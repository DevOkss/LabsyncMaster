using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LabsyncMaster
{
    public static class MasterCredentials
    {
        private static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC");

        private static readonly string PasswordPath = Path.Combine(Dir, "master-password");

        public static string PasswordFilePath => PasswordPath;

        public static bool HasPassword()
        {
            try
            {
                return File.Exists(PasswordPath)
                    && !string.IsNullOrWhiteSpace(File.ReadAllText(PasswordPath));
            }
            catch
            {
                return false;
            }
        }

        public static void Save(string password)
        {
            if (!Directory.Exists(Dir))
            {
                Directory.CreateDirectory(Dir);
            }
            File.WriteAllText(PasswordPath, CreateHash(password), new UTF8Encoding(false));
        }

        public static bool Verify(string password)
        {
            string stored;
            try
            {
                stored = File.ReadAllText(PasswordPath).Trim();
            }
            catch
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(stored))
            {
                return false;
            }

            var separator = stored.IndexOf(':');
            if (separator <= 0)
            {
                return false;
            }

            var salt = stored.Substring(0, separator);
            var computed = HashWithSalt(password, salt);
            return SlowEquals(computed, stored);
        }

        public static string CreateHash(string password)
        {
            var salt = Convert.ToBase64String(GenerateSalt())
                .Replace("+", "x")
                .Replace("/", "y")
                .Replace("=", "")
                .Substring(0, 8);
            return HashWithSalt(password, salt);
        }

        private static byte[] GenerateSalt()
        {
            using (var rng = RandomNumberGenerator.Create())
            {
                var salt = new byte[6];
                rng.GetBytes(salt);
                return salt;
            }
        }

        private static string HashWithSalt(string password, string salt)
        {
            var salted = salt + (password ?? string.Empty);
            byte[] bytes;
            using (var sha = SHA256.Create())
            {
                bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(salted));
            }

            var sb = new StringBuilder();
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return salt + ":" + sb;
        }

        private static bool SlowEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}
