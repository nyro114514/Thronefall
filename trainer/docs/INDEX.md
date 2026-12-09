# 任务 → 文件索引

| 任务 | 文件 |
| --- | --- |
| 登记游戏指纹 | `src/Game/GameProfile.cs` |
| 指定主线程锚点 | `src/Game/GameProfile.cs` |
| 识别房主/客户端/本地玩家 | `src/Game/GameAdapter.cs` |
| 实现菜单输入保护 | `src/Game/GameAdapter.cs` |
| 新增本地可用功能 | `src/Game/Local/`，继承 `LocalFeature` |
| 新增仅房主功能 | `src/Game/Host/`，继承 `HostFeature` |
| 注册功能到面板 | `GameProfile.CreateFeatures()` |
| 调整面板外观 | `src/MenuAppearance.cs`（固定区） |
| 调整配置项 | `src/TrainerConfig.cs` / 功能自身的 `OnBuildControls` |
| 改注入方式 | `launcher/MonoBridge.cs`（见 `docs/EXTENDING.md`） |
| 改 Harmony 来源 | `src/Trainer.csproj` 的 `HarmonyDir` |
| 查游戏 API | `scripts/Dump-GameApi.ps1` → `artifacts/api/index.md` |
| 自检填空 | `scripts/Verify-Profile.ps1` → `artifacts/verify/report.json` |
| 强制客户端身份自检 | 设置 `<项目名>_FORCE_ROLE=client`（实现见 `src/Features/RoleOverride.cs`） |
| 构建单文件 | `scripts/Build.ps1 -Launcher` |
| 记录验收证据 | `../../MAINTENANCE.md` |
