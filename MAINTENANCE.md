# 维护说明

版本：0.4.0。目标：Steam App 2239150，Build 26731534，Windows x64 Mono。游戏适配位于 `trainer/src/Game/`；框架通过模板 Update-Trainer.ps1 验证旧锁、备份并升级到 0.2.0，未用重写哈希绕过检查。

## 兼容与实现

`Assembly-CSharp.dll` SHA256：

```text
18204F1DCB9FECFBB26606E28CD1593E814D1D6D93524FA322EF005233C0230B
```

`Compatibility.Hashes` 直接读取 `GameProfile.AssemblyHashes`，不再需要模块初始化器或重复登记。主线程锚点为 `UnityEngine.EventSystems.EventSystem.Update`，主菜单即可加载面板。新版本必须重新核对接口及指纹。

| 位置 | 接入机制 |
| --- | --- |
| `GameAdapter` | `PlayerMovement.instance` 识别国王；菜单开启时拦截 Rewired 字符串输入、主动攻击缓冲、移动和交互 |
| `GameApi.Group` | 根据 `TaggedObject.Tags` 区分国王/敌方、建筑/士兵；查找父对象包含非激活对象；未知对象不归类 |
| `Host/AttackRange` | 对 `AutoAttack`、`ManualAttack` 及派生类攻击/索敌方法挂 prefix/postfix，临时覆盖 `TargetPriority.range` 和组件自身的 `range/_range/maxRange` |
| `Host/DamageMultiplier` | 在 `Hp.TakeDamage` 依据 `_damageComingFrom` 来源修改正数 `_amount`，治疗保持原样 |
| `Host/Gold` | 增加走 `PlayerInteraction.AddCoin`，向下设置真实 `balance`；开启锁定后每帧恢复余额 |
| `Host/KingCooldown` | 仅处理 `PlayerInteraction.ManualAttack` 且 `autoAttack == false` 的技能，在 `ManualAttack.Tick` 前增加冷却消退量 |

范围不修改共享 `Weapon`。同对象嵌套调用只覆盖一次，结束即恢复；若原游戏异常跳过 postfix，下一帧或停用时恢复遗留覆盖。原游戏在覆盖期间主动重设的范围值保留。技能动画、增益持续时间与原生触发条件保持游戏原有行为。

## 正式构建

需要 .NET 10 SDK 与本机游戏程序集，在根目录执行并替换占位路径：

```powershell
./trainer/scripts/Verify-Profile.ps1
./trainer/scripts/Build.ps1 -GameDir '<游戏目录>' -Dotnet '<SDK的dotnet.exe>' -Launcher
dotnet run --project trainer/tests/SmokeChecks.csproj -c Release
```

产物为 `trainer/artifacts/package/Thronefall.Trainer.Launcher.exe`，复制为根目录的 `Thronefall修改器.exe`。再运行 `./Thronefall修改器.exe --selftest`。正式产物不包含游戏 DLL、存档或反编译源码。

## 可复现的运行期检查

`src/Game/RuntimeChecks.cs` 仅在显式定义 `THRONEFALL_VERIFY` 时参与编译，正式产物不包含它。检查在 Unity 主线程创建非激活隔离对象，临时切换国王/交互静态引用，调用真实受伤、索敌和技能 Tick；finally 恢复引用、参数、补丁与对象，不进入实际战局存档流程。

先退出游戏、备份本机存档，再生成验证构建：

```powershell
dotnet build trainer/src/Trainer.csproj -c Release '-p:ManagedDir=<游戏目录>/thronefall_Data/Managed' '-p:DefineConstants=THRONEFALL_VERIFY'
dotnet build verification/Injector.csproj -c Release
# 把插件输出目录的DLL复制到独立payload目录，启动游戏后执行：
dotnet verification/bin/Release/net10.0/Injector.dll <游戏进程ID> '<payload目录>'
```

结果位于 `%LOCALAPPDATA%\Thronefall.Trainer\verification-report.txt`，同时暂时打开菜单并保存 `verification-menu.png`。结束后退出该游戏进程，再执行普通构建生成正式产物。同一 Mono 进程不能可靠地重新载入不同构建的同名 DLL。

当前已通过：编译、模板校验、离线逻辑、启动器自检、真实 Mono 隔离调用。菜单开关与鼠标恢复有日志和截图。未测：真实用户键鼠/手柄输入、全武器/DLC 实战、长时间稳定性。注入前游戏自身已有 Steam 初始化失败及缺失脚本警告，本次没有改动游戏文件。

## 0.2.0 控件与构建补充

倍率统一调用 FeatureControls.Number，滑杆为 0～10、步长 0.5，手动输入只校验非负且有限。配置不再附加 100/1000 等最大值；范围与伤害的大倍率计算避免产生无穷大。金币用 Integer 和 Button，技能重置用 Button，不再在游戏功能中写 GUILayout。国王冷却倍率 0 表示暂停恢复，0.5 表示半速，1 为原速；无冷却开关单独控制。

顶部分类与左侧功能导航由 Id/Page/Title 自动生成。设置页包含界面与诊断两个子项，右上角支持全部停用。倍率编辑器保留每个功能独立的输入状态，重绘时不会将 50.25 等手动值压回滑杆上限。

Build.ps1 先验证游戏适配，再从目标 EXE 导出所有原始图标尺寸，并通过 ApplicationIcon 编译进启动器；窗口图标继承启动器资源。运行期截图、57 项隔离检查结果和正式文件哈希位于 verification/v0.2.0/。未实际调用 DeepSeek Flash，模板易用性改进不代表对特定模型完成率的评测。

## 0.3.0 配置与日志管理

在最终 EXE 的启动器点击「配置与日志」，即可看到完整文件路径，并分别打开目录、复制路径、清理配置或日志。配置文件为 `%LOCALAPPDATA%\Thronefall.Trainer\config.ini`，游戏内修改器日志为同目录的 `trainer.log`，启动器日志为 `%TEMP%\Thronefall.Trainer.Launcher\launcher.log`。

配置清理需先退出游戏，下一次启动恢复默认参数。日志清理独立进行，继续使用时可能生成新日志；成功提示只在界面显示，不立即写回日志。清理只操作指定文件，不删除存档或整个目录。占用、权限等错误会明确显示。本次验证使用隔离样本，没有清理用户现有的真实配置与日志；两条路线均零警告构建，并通过实际单文件 EXE 的文件管理自检。

## 0.4.0 状态与新增功能

通过模板 Update-Trainer.ps1 先核对旧锁再备份迁移；0.4.0 框架备份见 UnityMonoTrainerTemplate/.history/upgrades/20261121-163139-* 和 20261121-163441-*。FeatureStateController 保存用户选择，实际 Enabled 由场景、身份、总暂停和会话共同决定。失败项同一上下文不逐帧重试；原生停用入口不会把保存选择写成 false。

AttackSpeed 依据本机实际 IL，仅替换 cooldown/DamageTimer 的 Time.deltaTime 减法，补丁覆盖 AutoAttack 各派生类的真实计时方法以及 autoAttack=true 的 ManualAttack.Tick。主动技能保持原样；高倍率最多按引擎每帧攻击一次，并限制负数积压，避免停用后长时间连发。无需每帧查找所有游戏对象。

FastSettlement 属于仅界面展示的 PresentationFeature，不要求国王存在。仅修改 EndOfMatchScoreUIHelper 已核实协程和 LevelUpScreenAnimation 的展示时间；XP使用原生Interact分支，按剩余XP和下一级门槛分配，避免放大delta产生额外经验。只自动关闭本结算拥有且已显示完成的奖励弹窗，保留最终继续按钮。经典模式已接入；永恒试炼独立 IUIAnimationSequence 未加速。停用撤回补丁，已完成的原生奖励不倒退。

验证构建中 QualitySettings.vSyncCount=0、targetFrameRate=30 只用于本轮单进程测试，正式构建不包含这些设置。验证前备份配置与存档；结束后恢复原配置，并比对已有存档哈希。82项隔离调用不等于整局奖励/存档回归；窗口捕获工具连续超时，因此真实鼠标悬停与完整交互未测，Unity自身截图确认菜单布局正常。

## 2026-11-22 攻击范围修正

旧版只改TargetPriority和攻击组件字段，漏了Weapon.SpawnAttackFx→DealSplashDamage→SplashDamageArea的实际物理范围；之前的索敌检查不足以证明能造成伤害。

Game/AttackReach.cs在选定来源的调用栈内临时放大施放者处的SplashDamageArea半径、盒半尺寸和相对中心，结束立即恢复；不修改共享Weapon、prefab或永久放大特效。ExplosionWeapon只调整本次maxRange参数，0倍直接跳过，避免原生默认值回落。AttackRange新增横扫外半径、盾爆范围和TargetPriorityExt.attackDistance，保留内半径。AimbotProjectile及派生类按真实firedBy/source传递追踪倍率，不追加伪造伤害。SpawnMA/SpawnWithFreeMA及投射物生成物只在创建时登记已知延迟/持续效果的来源，归池时清除，未知来源不猜为国王。

新增Game/RangeDamageChecks.cs仅在THRONEFALL_VERIFY构建使用。测试构造隔离Weapon、DamageModifyer、物理碰撞体、标签管理器和攻击特效，调用真实武器/爆炸/投射物/延迟攻击并读取真实HP；对象和临时全局引用均在finally恢复。全部110项通过，正式DLL不包含验证类。已有存档SHA256比对一致、修改器配置恢复测试前副本。未逐把实战覆盖全武器和DLC。固定区未修改，框架锁仍通过。

## 2026-11-22 奖励模式兼容与来源修正

真实奖励子关通过LevelInfo固定配置加载，仍为LocalGamestate.Classic；已检查北岩弓匕、渴石金币谜题/塔防及Sturmklamm One Man Army。角色和原生武器可定位，部分变体没有国王武器，不能把选择国王等同于增强全军。

用户日志中的ArithmeticException定位到旧ShapeState写特效子物体世界坐标。重写为SplashDamageArea方法的参数替换：QueryPosition/QueryRadius/QueryBox只生成查询值，不写Transform或字段；仅校验实际使用的形状，零缩放与NaN复用回归通过。

Game/DamageSources.cs在伤害功能自己的Harmony事务中记录已知Actor/Weapon/Projectile来源；生成物只在创建或激活时登记，归池/销毁清理。缺少_damageComingFrom时以当前已知来源做选择判断，不改未知来源、不放大治疗，不依赖AttackRange。GameAdapter.Tick只清理跟踪过的对象，无新增全场每帧扫描。

THRONEFALL_VERIFY构建含124项回归；THRONEFALL_BONUS_DIAG构建通过本地已知LevelInfo加载4个奖励场景，18项受控原生入口检查通过。诊断脚本、命令文件读取、测试目标和场景切换均不包含在正式DLL中。详细证据见verification/bonus-fix-20261122/。当前仍沿用模板0.4.0框架，固定区未改动。
