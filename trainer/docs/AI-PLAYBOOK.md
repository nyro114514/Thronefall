# AI 工作流

## 0. 判定路线

确认目标为 Windows x64 Unity Mono：`<游戏>_Data/Managed` 存在，且没有 `GameAssembly.dll`。发现 IL2CPP 或 32 位进程时停止，不要改模板硬做。

## 1. 扒数据

```powershell
./scripts/Dump-GameApi.ps1 -GameDir '<游戏目录>'
```

读 `artifacts/api/index.md`，确认本地玩家类型、角色/网络组件、输入入口、资源容器、主线程每帧方法。

## 2. 填身份

编辑 `src/Game/GameAdapter.cs`：

- `Role`：`Singleplayer` / `Host` / `Client` / `Unknown`
- `LocalPlayer`
- `IsLocalPlayer`
- `IsOtherPlayer`（保守默认 `true`）
- `IsLocalUsable`
- `IsHost` / `IsServer`
- `MainThreadAnchor`
- `Context`

## 3. 填指纹

编辑 `src/Game/GameProfile.cs` 的 `AssemblyHashes`，登记核实的程序集 SHA256。

## 4. 填锚点

在 `GameProfile.MainThreadAnchor` 指向一个每帧在主线程执行、注入后会被调用的方法。没有锚点就不创建面板。

## 5. 填输入保护

在 `GameAdapter.InstallInputProtection` 中屏蔽菜单打开时的本地移动、视角、交互和开火；`blocked` 已包含关闭后的两帧保护。

## 6. 填功能

- 只改自己可用范围：复制 `src/Features/FeatureTemplate.cs` 到 `src/Game/Local/`，继承 `LocalFeature`。
- 仅房主：复制到 `src/Game/Host/`，继承 `HostFeature`。
- 补丁统一用 `FeaturePatch.Prefix/Postfix`；`Local/` 的补丁方法先用 `TargetGuard.CanModify`。
- 每个功能声明 `Persistence`，并在 `OnDisable` 恢复原状。
- 在 `GameProfile.CreateFeatures()` 中注册。

## 7. 自检

```powershell
./scripts/Verify-Profile.ps1
```

按 `artifacts/verify/report.json` 的 `id` 修到全部通过。

## 8. 构建

```powershell
./scripts/Build.ps1 -GameDir '<游戏目录>' -Dotnet '<dotnet>' -Launcher
```

## 9. 验收

一台电脑可以完成：

- L0 构建通过、零警告。
- L1 注入成功，`trainer.log` 出现入口记录。
- L2 面板打开/关闭，鼠标恢复。
- L3 单机/房主功能实际生效，关闭后恢复。
- L4 设置 `Thronefall.Trainer_FORCE_ROLE=client` 后注入，确认 Host 功能锁定、`TargetGuard` 拒绝“其他玩家”目标。

需要第二台设备：

- L5 真实双端联机行为。未做就在 `../../MAINTENANCE.md` 写“未测”，不阻塞发布。
