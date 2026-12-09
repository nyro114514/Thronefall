// [FIXED] 数据目录：配置、日志、会话都放这里，不写游戏目录。
using System;
using System.IO;

namespace Thronefall.Trainer
{
    internal static class TrainerPaths
    {
        internal static string DataDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Thronefall.Trainer");

        internal static string ConfigFile => Path.Combine(DataDirectory, "config.ini");
        internal static string LogFile => Path.Combine(DataDirectory, "trainer.log");
        internal static string SessionFile => Path.Combine(DataDirectory, "thronefall.trainer.session");

        internal static void Ensure()
        {
            Directory.CreateDirectory(DataDirectory);
        }
    }
}
