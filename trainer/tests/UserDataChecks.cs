using System;
using System.IO;

internal static class UserDataChecks
{
    internal static void Run()
    {
        void Check(bool okay, string message) { if (!okay) throw new Exception(message); }
        string parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.DataChecks"));
        string root = Path.Combine(parent, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string config = Path.Combine(root, "config.ini"), log = Path.Combine(root, "trainer.log"), unrelated = Path.Combine(root, "other.cfg");
            File.WriteAllText(config, "preserve-until-clear"); File.WriteAllText(log, "old log"); File.WriteAllText(unrelated, "untouched");
            var files = new UserDataFiles(new[] {
                new UserDataFile("config", "配置", config, true, false),
                new UserDataFile("log", "日志", log, false, true),
                new UserDataFile("directory", "非法目录", root, false, false)
            }, "test");
            bool blocked = false;
            try { files.Clear("config", true); } catch (InvalidOperationException) { blocked = true; }
            Check(blocked && File.ReadAllText(config) == "preserve-until-clear", "运行中配置清理必须被阻止");
            Check(files.Clear("log", true) && !File.Exists(log), "独立清理日志");
            Check(File.Exists(config), "清理日志不能删除配置");
            Check(!files.Clear("log", false), "不存在的文件不能报告已删除");
            Check(files.Clear("config", false) && !File.Exists(config), "游戏退出后清理配置");
            blocked = false;
            try { files.Clear("../other.cfg", false); } catch (ArgumentException) { blocked = true; }
            Check(blocked && File.ReadAllText(unrelated) == "untouched", "未知路径不能清理");
            blocked = false;
            try { files.Clear("directory", false); } catch (IOException) { blocked = true; }
            Check(blocked && Directory.Exists(root), "禁止递归清理目录");
            File.WriteAllText(log, "locked log");
            using (var hold = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                blocked = false;
                try { files.Clear("log", false); } catch (IOException) { blocked = true; }
                Check(blocked, "文件被占用时不能显示清理成功");
            }
            Check(File.ReadAllText(log) == "locked log" && File.Exists(unrelated), "失败清理不能破坏其他文件");
            Console.WriteLine("PASS: 配置/日志独立清理、运行保护、路径限定、缺失与占用错误处理。");
        }
        finally
        {
            if (!Path.GetFullPath(root).StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("测试清理目录越界");
            Directory.Delete(root, true);
        }
    }
}
