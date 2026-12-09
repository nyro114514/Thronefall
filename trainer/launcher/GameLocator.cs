using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal static class GameLocator
{
    private static readonly int SteamAppId = 2239150;
    internal const string ProcessName = "thronefall";
    internal const string GameExe = "thronefall.exe";

    internal static string Find()
    {
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            try
            {
                string path = process.MainModule?.FileName;
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) return Path.GetDirectoryName(path);
            }
            catch { }
        }
        try
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrEmpty(steam))
            {
                string found = FromSteam(steam);
                if (found != null) return found;
            }
        }
        catch { }
        return null;
    }

    internal static string FromSteam(string steamRoot)
    {
        if (SteamAppId <= 0 || string.IsNullOrEmpty(steamRoot)) return null;
        var libraries = new List<string> { steamRoot };
        string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (Match match in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                libraries.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
        foreach (string library in libraries)
        {
            string manifest = Path.Combine(library, "steamapps", "appmanifest_2239150.acf");
            if (!File.Exists(manifest)) continue;
            Match match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s+\"([^\"]+)\"");
            if (!match.Success) continue;
            string root = Path.Combine(library, "steamapps", "common", match.Groups[1].Value);
            string inner = Path.Combine(root, "thronefall");
            if (File.Exists(Path.Combine(inner, GameExe))) return inner;
            if (File.Exists(Path.Combine(root, GameExe))) return root;
        }
        return null;
    }

    internal static string FindSteamExe()
    {
        try
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrEmpty(steam))
            {
                string exe = Path.Combine(steam, "steam.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        catch { }
        return null;
    }

    internal static bool IsGameRunning() => FindProcess() != null;

    internal static Process FindProcess()
    {
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            try
            {
                if (process.MainModule != null) return process;
            }
            catch { }
        }
        return null;
    }

    internal static void Launch(string gameDir)
    {
        string steam = FindSteamExe();
        if (SteamAppId > 0 && !string.IsNullOrEmpty(steam))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = steam,
                Arguments = "-applaunch 2239150",
                UseShellExecute = true
            });
            return;
        }
        string exe = Path.Combine(gameDir, GameExe);
        if (!File.Exists(exe)) throw new FileNotFoundException("找不到游戏可执行文件。", exe);
        Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = gameDir, UseShellExecute = true });
    }
}
