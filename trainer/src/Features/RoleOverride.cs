// [FIXED] 单机自检：用环境变量强制客户端/房主身份，只影响面板门控，不改变真实网络行为。
using System;

namespace Thronefall.Trainer
{
    internal static class RoleOverride
    {
        internal static NetworkRole? Forced
        {
            get
            {
                string value = Environment.GetEnvironmentVariable("Thronefall.Trainer_FORCE_ROLE");
                if (string.Equals(value, "client", StringComparison.OrdinalIgnoreCase)) return NetworkRole.Client;
                if (string.Equals(value, "host", StringComparison.OrdinalIgnoreCase)) return NetworkRole.Host;
                if (string.Equals(value, "singleplayer", StringComparison.OrdinalIgnoreCase)) return NetworkRole.Singleplayer;
                return null;
            }
        }

        internal static NetworkRole Effective(NetworkRole actual) => Forced ?? actual;
    }
}
