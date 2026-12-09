# 填空题示例

以下只是结构示例；哈希、类型名和成员名必须用 `Dump-GameApi.ps1` 对目标游戏重新核实。

## GameProfile

```csharp
internal static class GameProfile
{
    internal static readonly Dictionary<string, string> AssemblyHashes = new()
    {
        { "Assembly-CSharp.dll", "<对目标游戏计算出的 SHA256>" },
    };

    internal static MethodInfo MainThreadAnchor =>
        Compatibility.Method(typeof(PlayerController), "Update", typeof(void), Type.EmptyTypes);

    internal static ITrainerFeature[] CreateFeatures() => new ITrainerFeature[]
    {
        new Local.InfiniteAmmo(),
        new Local.SharedStashReach(),
        new Host.WorldTime(),
    };
}
```

## GameAdapter

```csharp
internal static class GameAdapter
{
    internal static NetworkRole Role =>
        GameNetwork.IsServer ? NetworkRole.Host : NetworkRole.Client;

    internal static object LocalPlayer => PlayerManager.LocalPlayer;
    internal static bool IsLocalPlayer(object entity) => ReferenceEquals(entity, LocalPlayer);
    internal static bool IsOtherPlayer(object entity) => entity is PlayerController player && !IsLocalPlayer(player);
    internal static bool IsLocalUsable(object entity) =>
        LocalPlayer != null && (entity is PlayerInventory || entity is SharedStash || entity is WorldItem);
    internal static bool IsHost => Role == NetworkRole.Host;
    internal static bool IsServer => GameNetwork.IsServer;
    internal static MethodInfo MainThreadAnchor => GameProfile.MainThreadAnchor;
    internal static object Context => GameNetwork.RoomId;
}
```

## Local 功能（补丁）

```csharp
internal sealed class InfiniteAmmo : LocalFeature
{
    public override string Id => "infinite_ammo";
    public override string Page => "物品与资源";
    public override string Title => "无限弹药";
    public override string Note => "只影响我的武器。";
    public override Persistence Persistence => Persistence.LocalOnly;

    private static MethodInfo _consume;
    private static bool _enabled;

    protected override void OnEnable(Harmony harmony)
    {
        _consume = Compatibility.Method(typeof(Weapon), "ConsumeAmmo", typeof(void), new[] { typeof(int) });
        FeaturePatch.Prefix<InfiniteAmmo>(harmony, _consume, nameof(Prefix));
        _enabled = true;
    }

    private static bool Prefix(Weapon __instance)
    {
        if (!_enabled) return true;
        if (!TargetGuard.CanModify(__instance)) return true;
        return false;
    }

    protected override void OnDisable() => _enabled = false;
}
```

## Host 功能

```csharp
internal sealed class WorldTime : HostFeature
{
    public override string Id => "world_time";
    public override string Page => "角色与生存";
    public override string Title => "世界时间";
    public override string Note => "需要房主权限。";
    public override Persistence Persistence => Persistence.HostAuthority;

    protected override void OnEnable(Harmony harmony) { /* 设置服务端时间 */ }
    protected override void OnDisable() { /* 恢复原时间 */ }
}
```
