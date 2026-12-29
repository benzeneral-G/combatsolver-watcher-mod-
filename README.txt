CombatSolver 观者适配（补丁）— 过渡版
版本：1.1.3（适配官方 CombatSolver 1.1.1）

安装位置：Slay the Spire 2\mods\CombatSolverWatcher\
ModId：CombatSolverWatcher

依赖：
- Watcher 观者角色 Mod（最低 0.10.22）
- 官方 CombatSolver（最低 1.1.1）
- STS2-RitsuLib（最低 0.6.16）

启用方式（官方 + 本补丁同时启用）：
1. 保持官方「CombatSolver」启用。
2. 启用「CombatSolver 观者适配（补丁）」。
3. 重启游戏。观者局由本 Mod 接管，其他角色局交给官方 CombatSolver。

工作原理：
- 两个 Mod 同时启用时，本 Mod 按当前跑局角色分流：观者局暂停官方求解器，
  其他角色局暂停本 Mod；不会同时求解同一场战斗。
- 分流状态见日志：%APPDATA%\SlayTheSpire2\logs\CombatSolverWatcher\
  搜索 [CombatSolverWatcher/Gate] 行。

说明：
- 当前是过渡版本：内部保留观者内核，但不是替换官方文件的独立版。
- 以后官方 CombatSolver 更新时，本 Mod 可能需要一起更新。
- 需要同时安装并启用 Watcher 观者角色 Mod、官方 CombatSolver 与 STS2-RitsuLib。
- 独立设置：%APPDATA%\SlayTheSpire2\combat_solver_watcher_settings.json
