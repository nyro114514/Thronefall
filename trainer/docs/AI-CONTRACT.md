# AI 契约

`Verify-Profile.ps1` 会读取本表对应的规则并输出 `artifacts/verify/report.json`。`template.lock.json` 由 `New-Trainer.ps1 -Mode Injector` 生成，保存生成后的固定区哈希。

| 编号 | 要求 | 检查方式 |
| --- | --- | --- |
| AI-01 | 固定区文件不可修改 | `template.lock.json` 中记录的 SHA256 必须匹配 |
| AI-02 | `src/Game/` 不允许残留 `TODO(` | 文本扫描 |
| AI-03 | `GameProfile` 的指纹、锚点、功能清单必须填写 | 指纹含 64 位十六进制；锚点不为 `null`；`CreateFeatures` 非空 |
| AI-04 | `GameAdapter` 必须实现角色、本地玩家、其他玩家、可用资源、主线程锚点、输入保护 | 成员名扫描 |
| AI-05 | 每个功能必须声明 `Persistence`，并成对实现 `OnEnable`/`OnDisable` | 文件扫描 + 接口约束 |
| AI-06 | `BOUNDARY` 块只允许出现在 `README.md` | 其他文件出现即失败 |
| MP-01 | `Local/` 的补丁方法必须包含 `TargetGuard.` 检查 | 文件扫描 |
| MP-02 | `Game/` 禁止直接调用 `harmony.Patch()`，统一用 `FeaturePatch` | 文件扫描 |
| MP-03 | `Local/` 禁止直接发送 RPC | 关键词扫描 |
| MP-04 | `Local/` 必须继承 `LocalFeature`，`Host/` 必须继承 `HostFeature` | 文件扫描 |
| MP-05 | 身份或目标未知时保持锁定 | `TrainerFeature.TryEnable` 与 `TargetGuard` 的实现约束 |

## 固定区与可替换实现

- 固定区：`src/` 下的非 `Game/` 文件、`launcher/`、`scripts/`、`tools/`、`tests/`。
- 可替换：注入器实现、Harmony 获取方式、主线程锚点发现方式、配置格式、面板渲染细节；替换时保持 `TrainerBootstrap.Install()`、`TrainerBehaviour`、`TargetGuard`、`FeaturePatch`、`ITrainerFeature` 的接口语义不变。
- 填空区：`src/Game/`。只改这里，不用改校验脚本。
