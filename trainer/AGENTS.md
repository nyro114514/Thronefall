# 修改器开发接续规则

1. 先读根目录 `MAINTENANCE.md` 与 `docs/AI-PLAYBOOK.md`，一次只做一个明确的小任务。
2. 游戏适配只修改 `src/Game/`，界面用 FeatureControls，功能注册自动产生两级导航。固定区文件有锁保护；若用户明确要求维护模板框架，可以改框架，但必须从模板升级并记录备份，不得只重写哈希绕过校验。
3. 先跑 `Dump-GameApi.ps1` 获取真实类型/方法/字段，不猜成员名，不照搬其他游戏的哈希或偏移。
4. `GameProfile` 的指纹、主线程锚点、功能清单必须填写；空值一律拒绝，不许用假哈希绕过。
5. `GameAdapter` 必须实现角色、本地玩家、其他玩家、可用资源判断和输入保护；识别不了就保持锁定。
6. 功能按目录选基类：`Local/` 用 `LocalFeature`，`Host/` 用 `HostFeature`；每个功能必须声明 `Persistence`。
7. 补丁统一用 `FeaturePatch.Prefix/Postfix`；`Local/` 的补丁方法必须先用 `TargetGuard.CanModify` 判断目标。禁止直接 `harmony.Patch(`，禁止直接发送 RPC。
8. 每个功能必须成对实现 `OnEnable`/`OnDisable`，禁止只改显示值；失败只回滚当前功能。
9. 构建、离线检查、单机/房主效果、强制客户端自检、真实双端联机是不同证据；未做的在根目录 `MAINTENANCE.md` 写“未测”，不能写成通过。

10. 倍率用 `ui.Number`，不要用连续 Slider 或另写 GUILayout；手动输入不能被滑杆上限钳制。按钮用 ui.Button，整数用 ui.Integer，复选用多个 ui.Toggle。
