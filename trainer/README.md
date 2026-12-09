<!-- BOUNDARY:BEGIN 唯一说明；其他文档/代码不出现、不引用。 -->
## 联机边界（唯一说明）

功能按 `Persistence` 标注实际效果：
- `LocalOnly`：只改本机，好友看不到。
- `NativePath`：走游戏原生使用入口，由游戏决定是否同步。
- `HostAuthority`：必须房主权限。

默认验收按**单机/房主**完成；真实客户端联机验证需要第二台设备，未做时在
根目录 `MAINTENANCE.md` 标“未测”，不得声称通过。
<!-- BOUNDARY:END -->

# Thronefall 修改器 单文件注入器模板

这是一个 Windows x64 / Unity Mono 的运行期注入模板，不依赖 BepInEx。最终产物是一个自包含的单文件启动器：双击后启动或附着游戏，注入插件，按 `Insert` 打开模板面板。通常面向 Unity 2021 及之后的 Mono 游戏；更老版本先核对 API 与 Harmony 兼容性。

## 需要什么

- 本机 .NET 10 SDK（构建启动器和离线检查）。
- 目标游戏的 Unity Mono 程序集（`<游戏>_Data/Managed`）。
- Harmony：默认通过 NuGet 还原 `Lib.Harmony`；也可以传 `-HarmonyDir <0Harmony 所在目录>` 完全离线。
- 目标必须是 Windows x64 Unity Mono；IL2CPP 和 32 位进程会直接拒绝。

## 构建

```powershell
./scripts/Build.ps1 -GameDir '<游戏目录>' -Dotnet '<dotnet 路径>'
# 需要单文件启动器时：
./scripts/Build.ps1 -GameDir '<游戏目录>' -Dotnet '<dotnet 路径>' -Launcher
# 完全离线使用本机 Harmony：
./scripts/Build.ps1 -GameDir '<游戏目录>' -HarmonyDir '<0Harmony 目录>' -Launcher
```

输出：

- `artifacts/payload/`：插件 DLL 与运行时依赖。
- `artifacts/package/<项目名>.Launcher.exe`：单文件启动器。

## 使用

1. 双击启动器，确认游戏目录。
2. 游戏未运行：点「启动并注入」；游戏已运行：点「注入到运行中」。
3. 游戏中按 `Insert` 打开/关闭面板。
4. 关闭启动器：20 秒内全部功能停用；退出游戏后删除临时 payload。

运行期游戏内只写 `%LOCALAPPDATA%\<项目名>\`（配置、日志、会话）；启动器把 payload 临时解压到 `%TEMP%`，游戏退出后删除；不向游戏目录写文件。

## 离线检查

```powershell
./scripts/Verify-Profile.ps1
./scripts/Dump-GameApi.ps1 -GameDir '<游戏目录>' [-CecilDir '<Mono.Cecil 目录>']
dotnet run --project tests/SmokeChecks.csproj -c Release
```

- `Verify-Profile.ps1` 检查填空题是否填完，输出 `artifacts/verify/report.json`。
- `Dump-GameApi.ps1` 离线导出游戏程序集的类型/方法/字段清单到 `artifacts/api/`。
- `SmokeChecks` 验证注入 stub、PE 导出、会话、配置、目标守卫等纯逻辑。

## 目录

```
src/                  固定骨架 + Features 框架
src/Game/             AI 只改这里：GameProfile、GameAdapter、Local/、Host/
launcher/             单文件注入器
scripts/              构建、自检、API 导出
tools/ApiDump/        程序集 API 导出工具
tests/SmokeChecks/    离线检查
docs/                 AI 契约、流程、示例、扩展说明
```

构建、注入、面板、单机/房主效果、强制客户端自检、真实双端联机是不同证据等级，分别记录在根目录 `MAINTENANCE.md`；未做的写“未测”。
