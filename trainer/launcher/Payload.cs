using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;

internal static class Payload
{
    internal static string Extract()
    {
        string directory = Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.Launcher", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        {
            if (stream == null) throw new InvalidOperationException("启动器内缺少 payload.zip。");
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                archive.ExtractToDirectory(directory, true);
        }
        return directory;
    }

    internal static void Delete(string directory)
    {
        if (string.IsNullOrEmpty(directory)) return;
        try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { }
    }
}
