using System;
using System.Collections.Generic;
using System.IO;
using Thronefall.Trainer;

internal sealed class UserDataFile
{
    internal readonly string Key, Label, Path;
    internal readonly bool RequiresGameExit, IsLog;
    internal UserDataFile(string key, string label, string path, bool requiresGameExit, bool isLog)
    { Key = key; Label = label; Path = System.IO.Path.GetFullPath(path); RequiresGameExit = requiresGameExit; IsLog = isLog; }
}

// 只允许操作明确列出的文件，不接受用户输入的删除路径，不递归删除目录。
internal sealed class UserDataFiles
{
    internal readonly IReadOnlyList<UserDataFile> Items;
    internal readonly string Description;
    internal UserDataFiles(IEnumerable<UserDataFile> files, string description)
    {
        var list = new List<UserDataFile>(files);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in list) if (!keys.Add(file.Key)) throw new ArgumentException("重复的文件标识。");
        Items = list.AsReadOnly(); Description = description;
    }

    internal static UserDataFiles ForGame(string gameDirectory)
    {
        return new UserDataFiles(new[] {
            new UserDataFile("config", "修改器配置", TrainerPaths.ConfigFile, true, false),
            new UserDataFile("trainer_log", "游戏内修改器日志", TrainerPaths.LogFile, false, true),
            new UserDataFile("launcher_log", "启动器日志", Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.Launcher", "launcher.log"), false, true)
        }, "清理配置后，下次启动游戏将使用默认参数；请先退出游戏。运行中的日志清理后可能继续生成。");
    }

    internal bool Clear(string key, bool gameRunning)
    {
        UserDataFile target = null;
        foreach (var file in Items) if (file.Key == key) { target = file; break; }
        if (target == null) throw new ArgumentException("未知文件标识，未执行清理。", nameof(key));
        if (target.RequiresGameExit && gameRunning) throw new InvalidOperationException("请先退出游戏，再清理此文件，避免运行中的程序写回旧内容。");
        if (Directory.Exists(target.Path)) throw new IOException("目标是目录，未执行清理。");
        if (!File.Exists(target.Path)) return false;
        if ((File.GetAttributes(target.Path) & FileAttributes.ReparsePoint) != 0) throw new IOException("目标是链接文件，请打开目录检查后自行处理。");
        File.Delete(target.Path);
        return true;
    }
}
