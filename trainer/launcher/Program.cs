using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest-data")
        {
            try
            {
                UserDataChecks.Run();
                if (args.Length > 1)
                {
                    Application.SetHighDpiMode(HighDpiMode.SystemAware);
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    DataFilesForm.SavePreview(UserDataFiles.ForGame(GameLocator.Find()), args[1]);
                }
                Environment.ExitCode = 0;
            }
            catch (Exception ex) { LogToFile("data selftest failed: " + ex); Environment.ExitCode = 1; }
            return;
        }

        if (args.Length > 0)
        {
            switch (args[0])
            {
                case "--cleanup": Cleanup(); return;
                case "--undo": Undo(); return;
                case "--inject": InjectMode(args); return;
                case "--selftest": Environment.Exit(SelfTest() ? 0 : 1); return;
            }
        }

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }

    private static void Cleanup()
    {
        LogToFile("cleanup wait");
        for (int i = 0; i < 21600; i++)
        {
            if (!GameLocator.IsGameRunning()) break;
            Thread.Sleep(2000);
        }
        if (GameLocator.IsGameRunning())
        {
            LogToFile("cleanup skipped: game still running");
            return;
        }
        try
        {
            DeletePayload(Session.ReadPayloadDirectory());
            Session.Clear();
            LogToFile("cleanup done");
        }
        catch (Exception ex)
        {
            LogToFile("cleanup failed: " + ex);
        }
    }

    private static void Undo()
    {
        try
        {
            if (Directory.Exists(PayloadRoot))
            {
                foreach (string directory in Directory.GetDirectories(PayloadRoot))
                    DeletePayload(directory);
            }
            Session.Clear();
            LogToFile("undo done");
        }
        catch (Exception ex)
        {
            LogToFile("undo failed: " + ex);
        }
    }

    private static void InjectMode(string[] args)
    {
        try
        {
            if (args.Length < 2 || !int.TryParse(args[1], out int pid))
                throw new ArgumentException("用法：--inject <pid>");
            string payload = Payload.Extract();
            string summary = MonoBridge.Inject(pid, payload);
            Session.Write("running", DateTime.Now.ToString("yyyyMMdd-HHmmss"), payload);
            LogToFile("inject ok: " + summary);
        }
        catch (Exception ex)
        {
            LogToFile("inject failed: " + ex);
        }
    }

    private static bool SelfTest()
    {
        try
        {
            using (Process process = Process.GetCurrentProcess())
            {
                ProcessModule module = process.Modules.Cast<ProcessModule>()
                    .FirstOrDefault(item => string.Equals(item.ModuleName, "kernel32.dll", StringComparison.OrdinalIgnoreCase));
                if (module == null) throw new InvalidOperationException("找不到 kernel32.dll。");
                PeExports exports = PeExports.Read(process.Handle, (ulong)module.BaseAddress.ToInt64());
                if (exports.Count == 0) throw new InvalidOperationException("导出表为空。");
                if (!exports.TryGet("CreateRemoteThread", out _)) throw new InvalidOperationException("缺少 CreateRemoteThread 导出。");
            }
            byte[] stub = RemoteCall.BuildStub(1, 2, 3, 4, 5, 6, 7, 8);
            if (stub.Length <= 50) throw new InvalidOperationException("stub 长度异常。");

            string payload = Payload.Extract();
            try
            {
                if (!File.Exists(Path.Combine(payload, "Thronefall.Trainer.dll")))
                    throw new InvalidOperationException("payload 缺少插件 DLL。");
                if (!File.Exists(Path.Combine(payload, "0Harmony.dll")))
                    throw new InvalidOperationException("payload 缺少 0Harmony.dll。");
            }
            finally
            {
                Payload.Delete(payload);
            }

            LogToFile("selftest ok");
            return true;
        }
        catch (Exception ex)
        {
            LogToFile("selftest failed: " + ex);
            return false;
        }
    }

    internal static string PayloadRoot => Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.Launcher");

    internal static void DeletePayload(string directory)
    {
        if (string.IsNullOrEmpty(directory)) return;
        string full = Path.GetFullPath(directory);
        string root = Path.GetFullPath(PayloadRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("拒绝删除临时目录以外的路径：" + full);
        if (Directory.Exists(full)) Directory.Delete(full, true);
    }

    internal static void LogToFile(string message)
    {
        try
        {
            Directory.CreateDirectory(PayloadRoot);
            File.AppendAllText(Path.Combine(PayloadRoot, "launcher.log"),
                DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
        }
        catch { }
    }
}
