// [FIXED] 日志：文件 + 可选 Unity 控制台镜像；方法名与 BepInEx 的 ManualLogSource 保持一致。
using System;
using System.IO;
using System.Text;

namespace Thronefall.Trainer
{
    internal sealed class TrainerLog
    {
        private static readonly object Sync = new object();
        internal static Action<string> MirrorInfo;
        internal static Action<string> MirrorWarning;
        internal static Action<string> MirrorError;
        internal static readonly TrainerLog Bootstrap = new TrainerLog("bootstrap");

        private readonly string _prefix;

        internal TrainerLog(string prefix)
        {
            _prefix = prefix;
        }

        internal void LogInfo(string message) => Write("INFO", message, MirrorInfo);
        internal void LogWarning(string message) => Write("WARN", message, MirrorWarning);
        internal void LogError(string message) => Write("ERROR", message, MirrorError);
        internal void LogError(Exception ex) => Write("ERROR", ex?.ToString() ?? "null", MirrorError);

        private void Write(string level, string message, Action<string> mirror)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] [" + _prefix + "] " + message;
            try
            {
                TrainerPaths.Ensure();
                lock (Sync)
                {
                    if (File.Exists(TrainerPaths.LogFile) && new FileInfo(TrainerPaths.LogFile).Length > 2 * 1024 * 1024)
                    {
                        string old = TrainerPaths.LogFile + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(TrainerPaths.LogFile, old);
                    }
                    File.AppendAllText(TrainerPaths.LogFile, line + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch { }
            try { mirror?.Invoke(line); } catch { }
        }
    }
}
