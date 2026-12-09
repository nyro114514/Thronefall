using System;
using System.IO;
using System.Text;
using Thronefall.Trainer;

internal static class Session
{
    internal static void Write(string state, string id, string payloadDirectory)
        => WriteTo(TrainerPaths.SessionFile, state, id, payloadDirectory);

    internal static void WriteTo(string path, string state, string id, string payloadDirectory)
    {
        TrainerPaths.Ensure();
        string content = "state=" + state + "\n" +
                         "id=" + id + "\n" +
                         "heartbeat=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "\n" +
                         "payloadDir=" + payloadDirectory + "\n";
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    internal static string ReadPayloadDirectory() => ReadPayloadDirectory(TrainerPaths.SessionFile);

    internal static string ReadPayloadDirectory(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            foreach (string line in File.ReadAllLines(path))
                if (line.StartsWith("payloadDir=", StringComparison.Ordinal))
                    return line.Substring("payloadDir=".Length).Trim();
        }
        catch { }
        return null;
    }

    internal static void Clear() => Clear(TrainerPaths.SessionFile);

    internal static void Clear(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
