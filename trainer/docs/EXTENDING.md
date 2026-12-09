# 换方案时守什么

模板把“契约”和“实现”分开：换注入方式、Harmony 来源、配置格式都可以，但下面的接口语义不能变。

## 可以替换

- `launcher/MonoBridge.cs` 的注入方式（例如改成 Doorstop 式启动加载）。
- Harmony 的获取方式（NuGet、`-HarmonyDir`、自建）。
- `TrainerBootstrap.GenericAnchor()` 的锚点发现策略。
- `TrainerConfig` 的存储格式（INI → JSON）。
- `MenuAppearance` 的视觉细节。

## 不能破坏

| 接口 | 必须保持 |
| --- | --- |
| `TrainerBootstrap.Install()` | 全局命名空间、公开静态、无参数；加载后能创建面板宿主 |
| `TrainerBehaviour` | 在主线程创建；`Update` 驱动功能；`OnDestroy` 停用并保存配置 |
| `GameProfile` | `AssemblyHashes`、`MainThreadAnchor`、`CreateFeatures()` |
| `GameAdapter` | `Role`、`LocalPlayer`、`IsLocalPlayer`、`IsOtherPlayer`、`IsLocalUsable`、`IsHost`、`IsServer`、`InstallInputProtection` |
| `ITrainerFeature` / `TrainerFeature` | 启用/停用成对；失败只回滚自己 |
| `TargetGuard` | `CanModify` 语义：其他玩家 false，未知 false |
| `FeaturePatch` | `Game/` 只通过它挂补丁 |
| 数据目录 | 只写 `%LOCALAPPDATA%\<项目名>\`，不写游戏目录 |

改完后重新生成 `template.lock.json`（或重新跑 `New-Trainer.ps1 -Mode Injector`），再跑 `Verify-Profile.ps1` 和 `SmokeChecks`。
