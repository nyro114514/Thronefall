using System.Diagnostics;
using Thronefall.Trainer;

NumberChecks.Run();
FeatureStateChecks.Run();
UserDataChecks.Run();

static void Check(bool value, string name)
{
    if (!value) throw new Exception(name);
}

var root = Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.SmokeChecks", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    // 注入 stub 布局
    byte[] withAttach = RemoteCall.BuildStub(1, 2, 3, 4, 5, 6, 7, 8);
    byte[] withoutAttach = RemoteCall.BuildStub(0, 0, 3, 4, 5, 6, 7, 8);
    Check(withAttach.Length > withoutAttach.Length, "attach prelude");
    Check(withAttach[0] == 0x48 && withAttach[1] == 0x83 && withAttach[2] == 0xEC && withAttach[3] == 0x28, "stub prologue");
    Check(withAttach[^1] == 0xC3, "stub ret");

    // PE 导出解析（当前进程）
    using (Process process = Process.GetCurrentProcess())
    {
        ProcessModule module = process.Modules.Cast<ProcessModule>()
            .First(item => string.Equals(item.ModuleName, "kernel32.dll", StringComparison.OrdinalIgnoreCase));
        PeExports exports = PeExports.Read(process.Handle, (ulong)module.BaseAddress.ToInt64());
        Check(exports.Count > 0, "PE exports not empty");
        Check(exports.TryGet("CreateRemoteThread", out _), "PE export CreateRemoteThread");
    }

    // 会话文件
    string sessionPath = Path.Combine(root, "session");
    Session.WriteTo(sessionPath, "running", "id", "payload");
    Check(File.ReadAllText(sessionPath).Contains("payloadDir=payload", StringComparison.Ordinal), "session write");
    Check(Session.ReadPayloadDirectory(sessionPath) == "payload", "session read");
    Session.Clear(sessionPath);
    Check(!File.Exists(sessionPath), "session clear");

    // 配置往返与范围 clamp
    string configPath = Path.Combine(root, "config.ini");
    var config = new TrainerConfig(configPath);
    var scale = config.Bind("界面", "缩放", 1f, new ConfigDescription("x", new AcceptableValueRange<float>(0.7f, 1.4f)));
    var key = config.Bind("界面", "热键", ConsoleKey.Insert);
    scale.Value = 9f;
    Check(Math.Abs(scale.Value - 1.4f) < 0.001f, "config clamp");
    key.Value = ConsoleKey.F9;
    var enabled = config.Bind("功能启用状态", "attack_speed", false);
    enabled.Value = true;
    config.Save();

    var reloaded = new TrainerConfig(configPath);
    var scale2 = reloaded.Bind("界面", "缩放", 1f, new ConfigDescription("x", new AcceptableValueRange<float>(0.7f, 1.4f)));
    var key2 = reloaded.Bind("界面", "热键", ConsoleKey.Insert);
    Check(Math.Abs(scale2.Value - 1.4f) < 0.001f, "config roundtrip float");
    Check(key2.Value == ConsoleKey.F9, "config roundtrip enum");
    Check(reloaded.Bind("功能启用状态", "attack_speed", false).Value, "config roundtrip feature enabled");

    // 目标守卫
    var policy = new FakeTargetPolicy();
    Check(!TargetGuard.CanModify(null, policy), "target null");
    policy.Other = true; policy.Usable = true;
    Check(!TargetGuard.CanModify(new object(), policy), "target other");
    policy.Other = false; policy.Usable = true;
    Check(TargetGuard.CanModify(new object(), policy), "target usable");
    policy.Other = false; policy.Usable = false;
    Check(!TargetGuard.CanModify(new object(), policy), "target unknown");

    // 空兼容表拒绝
    bool refused = false;
    try { Compatibility.CheckFiles(root); } catch (InvalidOperationException) { refused = true; }
    Check(refused, "empty compatibility refused");

    // 热键规则
    Check(MenuHotkeyRules.CanBind(ConsoleKey.K) && !MenuHotkeyRules.CanBind(ConsoleKey.Escape), "hotkey bind");
    Check(MenuHotkeyRules.Label(ConsoleKey.F9, ConsoleModifiers.Control | ConsoleModifiers.Shift) == "Ctrl + Shift + F9", "hotkey label");

    Console.WriteLine("PASS: stub、PE、会话、配置、目标守卫、空兼容、热键。");
}
finally
{
    string full = Path.GetFullPath(root);
    if (!full.StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Thronefall.Trainer.SmokeChecks")) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        throw new Exception("测试清理路径越界");
    Directory.Delete(full, true);
}

namespace Thronefall.Trainer
{
    internal static class GameProfile
    {
        internal static readonly Dictionary<string, string> AssemblyHashes = new Dictionary<string, string>();
    }

    internal static class GameAdapter
    {
        internal static ITargetPolicy Policy => new FakeTargetPolicy();
    }

    internal sealed class FakeTargetPolicy : ITargetPolicy
    {
        public bool Other { get; set; }
        public bool Usable { get; set; }
        public bool IsOtherPlayer(object entity) => Other;
        public bool IsLocalUsable(object entity) => Usable;
    }
}
