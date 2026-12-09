using System;
using System.Collections.Generic;
using Thronefall.Trainer;

internal static class FeatureStateChecks
{
    internal static void Run()
    {
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
        var saved = new Dictionary<string, bool> { { "a", true }, { "b", false }, { "broken", true } };
        var a = new FakeSwitch("a"); var b = new FakeSwitch("b"); var broken = new FakeSwitch("broken") { Fail = true };
        var state = new FeatureStateController(new[] { a, b, broken }, id => saved[id], (id, value) => saved[id] = value);
        state.Reconcile(_ => false);
        Check(!a.Enabled && a.Attempts == 0, "unavailable context waits");
        state.Reconcile(_ => true);
        Check(a.Enabled && !b.Enabled && broken.Attempts == 1, "restores exact selected set; isolated failure");
        state.Reconcile(_ => true);
        Check(broken.Attempts == 1, "failure does not retry every frame");
        state.SetSuspended(true); state.Reconcile(_ => true);
        Check(!a.Enabled && state.Selected("a") && saved["a"], "temporary disable preserves saved selection");
        state.Select("b", true); state.Reconcile(_ => true);
        Check(!b.Enabled && saved["b"], "editing while paused changes selection only");
        state.ResetContext(); state.Reconcile(_ => true);
        Check(state.Suspended && !a.Enabled, "scene change while paused stays paused");
        state.SetSuspended(false); state.Reconcile(_ => true);
        Check(a.Enabled && b.Enabled && !broken.Enabled, "restores full previous combination");
        state.Select("a", false); state.ResetContext(); state.Reconcile(_ => true);
        Check(!a.Enabled && b.Enabled && !saved["a"], "individual off persists across scenes");
        state.Reconcile(_ => false);
        Check(!b.Enabled && state.Selected("b"), "authority loss removes effects only");
        state.Reconcile(_ => true);
        Check(b.Enabled, "authority recovery restores selection");
        b.Disable(); int attempts = b.Attempts; state.Reconcile(_ => true);
        Check(!b.Enabled && b.Attempts == attempts, "runtime failure stays off until retry");
        state.Select("b", true); state.Reconcile(_ => true);
        Check(b.Enabled, "manual retry works");
        var restarted = new FeatureStateController(new[] { new FakeSwitch("a"), new FakeSwitch("b"), new FakeSwitch("broken") }, id => saved[id], (id, value) => saved[id] = value);
        Check(!restarted.Selected("a") && restarted.Selected("b") && !restarted.Suspended, "restart reads saved choices, pause remains temporary");
        Console.WriteLine("PASS: 功能组合保存、角色等待、临时停用/恢复、暂停中编辑/切关、失败隔离与权限恢复。");
    }
    private sealed class FakeSwitch : IFeatureSwitch
    {
        public string Id { get; }
        public bool Enabled { get; private set; }
        internal int Attempts;
        internal bool Fail;
        internal FakeSwitch(string id) { Id = id; }
        public bool TryEnable() { Attempts++; Enabled = !Fail; return Enabled; }
        public void Disable() { Enabled = false; }
    }
}
