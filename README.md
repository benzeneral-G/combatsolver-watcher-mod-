# CombatSolver 观者适配（补丁）

**Watcher Adapter for CombatSolver**

> 过渡期补丁：需要与官方 **CombatSolver** 同时启用，不替换官方文件。
> A transitional companion patch for the official **CombatSolver** mod.

![CombatSolver 观者适配（补丁）](image.png)

## 这是什么

让 [CombatSolver](https://steamcommunity.com/sharedfiles/filedetails/?id=3790899961) 能在
观者（Watcher）角色 Mod 下正常规划战斗的适配补丁。

- 观者局：由本补丁接管求解；
- 其他角色局：交还官方 CombatSolver 求解；
- 两个 Mod 按角色分流，不会同时求解同一场战斗。

Steam 创意工坊条目：<https://steamcommunity.com/sharedfiles/filedetails/?id=3863553373>
（首次上传正在审核；审核通过前该条目仅作者可见。）

## 依赖

以下 Mod **必须同时安装并启用**：

| Mod | 最低版本 | 创意工坊 |
|---|---|---|
| Watcher（Boninall） | 0.10.22 | [3747526116](https://steamcommunity.com/sharedfiles/filedetails/?id=3747526116) |
| CombatSolver（Torch） | 1.1.1 | [3790899961](https://steamcommunity.com/sharedfiles/filedetails/?id=3790899961) |
| STS2-RitsuLib（OLC） | 0.6.16 | [3747602295](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295) |

游戏版本：**v0.115.0**（public-beta）。

## 安装

### 创意工坊

订阅上面的三个依赖和本补丁，在游戏 Mod 列表中确认它们都已启用，然后重启游戏。

**不要关闭官方 CombatSolver。** 本补丁依赖它；启用本补丁时官方 CombatSolver 也必须启用。

### 手动安装

从 GitHub Releases 下载 `CombatSolverWatcher-1.1.3.zip`，解压到：

```text
Slay the Spire 2/mods/CombatSolverWatcher/
  CombatSolverWatcher.dll
  CombatSolverWatcher.json
  README.txt
  LICENSE
  THIRD_PARTY_NOTICES.md
```

## 覆盖内容

- 观者卡牌、姿态（平静 / 愤怒 / 神性）、真言、预见（Scry）、许愿（Wish）与勤学精进（Lesson Learned）成长；
- 观者抽牌、选牌、保留、费用、格挡、伤害等战斗结算；
- 观者回合准备的选牌（例如先见之明的 Scry、冥想的选牌）；
- 官方求解器与补丁按角色分流，互不重复求解。

## 已知限制

- **过渡版本**：依赖官方 CombatSolver 1.1.1 的运行方式；官方更新后，本补丁可能需要同步更新。
- 仅支持单人模式；多人模式未验证。
- 目前只适配观者角色；其他会改变战斗的 Mod 不在适配范围内。
- 观者卡牌组合很多，仍可能存在未覆盖的交互边界。
- 如果分流或选牌出现问题，请把以下目录中的日志附在问题报告中：
  `%APPDATA%\SlayTheSpire2\logs\CombatSolverWatcher\`。

## 从源码构建

本仓库只包含本补丁的源码、构建脚本和必要说明。**不包含游戏 DLL、RitsuLib DLL，也不包含上游 CombatSolver 的完整开发资料。**

### 环境

- .NET 9 SDK；
- 《Slay the Spire 2》v0.115.0；
- 已安装 Watcher 与 STS2-RitsuLib（构建时会引用它们提供的 DLL）；
- PowerShell（示例命令）。

1. 把 `local.props.example` 复制为 `local.props`，按本机路径修改。

2. 生成公开化的游戏引用（**不要从仓库下载或提交这个 DLL**，用自己游戏里的 `sts2.dll` 生成）：

```powershell
New-Item -ItemType Directory -Force refs | Out-Null
dotnet run --project tools\Publicize\Publicize.csproj -- `
  "D:\games\steam\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64\sts2.dll" `
  "refs\sts2.publicized.dll"
```

3. 构建离线项目（当前发布版使用的构建路径）：

```powershell
dotnet build CombatSolver.offline.csproj -c Release -m:2
```

产物：

```text
bin\Release\net9.0\CombatSolverWatcher.dll
```

4. 如需用官方 Godot 工程构建，可使用 `CombatSolver.csproj`（Godot.NET.Sdk 4.5.1 + Krafs.Publicizer）；该路径需要本机安装对应 SDK 和 NuGet 包。

> `refs/sts2.publicized.dll` 和 `local.props` 已写入 `.gitignore`，属于本机生成的引用，不应上传到 GitHub。

## 许可与致谢

- **CombatSolver** 原作者：Torch / Torch1230（MIT）
- 部分核心源自 hotwords123 的 Random Foreseer（见 `LICENSE`）
- **Watcher** 角色 Mod 作者：Boninall
- **RitsuLib** 作者：OLC

本补丁基于 CombatSolver 1.1.1 源码修改，沿用其 MIT 许可；详见 [LICENSE](LICENSE) 与
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。本仓库不重新分发官方 CombatSolver、Watcher 或 RitsuLib 的文件。

封面图使用 Watcher 创意工坊页面的观者插画，相关版权归原作者 / Mega Crit 所有，仅用于本模组展示；该图像不在本仓库的 MIT 源码许可范围内。

维护者：ben（Steam）/ benzeneral-G（GitHub）
