using System;
using Newtonsoft.Json;

namespace LabsyncMaster
{
    public class MasterSettings
    {
        public const int DefaultPort = 45873;

        public int Port { get; set; } = DefaultPort;
        public string SecretProtected { get; set; } = string.Empty;

        [JsonIgnore]
        public string Secret { get; set; } = string.Empty;

        public void Normalize()
        {
            if (Port < 1 || Port > 65535)
            {
                Port = DefaultPort;
            }
        }
    }
}
