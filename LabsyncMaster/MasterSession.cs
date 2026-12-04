using System;

namespace LabsyncMaster
{
    public enum MasterRole
    {
        Administrator,
        Teacher,
    }

    public sealed class MasterSession
    {
        private MasterSession(MasterRole role, string displayName, string username, string token)
        {
            Role = role;
            DisplayName = displayName ?? string.Empty;
            Username = username ?? string.Empty;
            Token = token ?? string.Empty;
        }

        public MasterRole Role { get; }
        public string DisplayName { get; }
        public string Username { get; }
        public string Token { get; }
        public bool IsAdministrator => Role == MasterRole.Administrator;
        public bool IsTeacher => Role == MasterRole.Teacher;

        public static MasterSession Administrator(string displayName = "Administrator")
        {
            return new MasterSession(MasterRole.Administrator, displayName, "admin", string.Empty);
        }

        public static MasterSession Teacher(string displayName, string username, string token)
        {
            return new MasterSession(MasterRole.Teacher, displayName, username, token);
        }
    }
}
