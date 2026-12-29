# CombatSolver 观者适配（补丁）1.1.3

本版本在 1.1.2 的修复基础上，按创意工坊上架要求移除了不兼容的功能，仍作为官方 **CombatSolver 1.1.1** 的过渡适配补丁使用。

## 合规调整

- 移除了**预战预测**功能：不再启动独立的无头游戏进程，也不再对外提供战前模拟 API。
- 移除了系统托盘完成通知的 Windows 原生调用。
- 不再在运行时加载提交物之外的程序集；继续使用已启用的官方 CombatSolver 作为依赖。
- 以上调整不影响战斗中的路线求解，也不影响观者的预见、许愿、姿态等卡牌机制。

## 修复内容（包含 1.1.2）

- **修复「当头棒喝」的格挡与战损预测偏差**：其格挡不再错误受到敏捷加成，但仍会正确受到卡牌格挡加成（如 Paels' Legion），与实机一致。
- **修复「许愿」相关流程**：许愿的选项现在会正常参与规划并执行；力量、覆甲、金币的升级数值与实机一致，选项中文名不再显示原始 ID。
- **修复非观者局出现双求解器**：切换到其他角色后，本补丁会及时停止接管，由官方 CombatSolver 单独求解。
- **修复多张印牌/选牌效果与实机不一致**：他山之石、大奖、发现、飞溅、花样百出等效果现在使用正确的角色牌池与随机顺序，连续印牌时后续选项也能与实机一致。
- **修复部分生成牌/占位牌导致卡名预热异常或显示原始 ID**。

## 兼容性

- 需要与官方 CombatSolver 同时启用，不要关闭官方 CombatSolver。
- 依赖：Watcher 0.10.22+、CombatSolver 1.1.1、STS2-RitsuLib 0.6.16+。
- 游戏版本：v0.115.0（public-beta）。

## 已知限制

- 官方 CombatSolver 更新后，本补丁可能需要同步更新。
- 仅支持单人模式；多人模式未验证。
- 其他会改变战斗的 Mod 未适配。
- 观者卡牌组合较多，仍可能存在未覆盖的交互边界；遇到问题请附日志。

## 手动安装

下载 `CombatSolverWatcher-1.1.3.zip`，解压到 `Slay the Spire 2/mods/CombatSolverWatcher/`。

---

# CombatSolver Watcher Adapter 1.1.3

This release keeps the 1.1.2 fixes and removes features that are not permitted in a Workshop submission. It remains a transitional adapter for the official **CombatSolver 1.1.1** mod.

## Compliance changes

- Removed the **pre-combat forecast** feature: it no longer launches a separate headless game process or exposes a pre-battle simulation API.
- Removed the Windows native system-tray completion notification.
- Removed runtime loading of assemblies outside this submission; the enabled official CombatSolver remains the declared dependency.
- These changes do not affect in-combat route solving or Watcher's Scry, Wish, or stance mechanics.

## Fixes (includes 1.1.2)

- **Wallop block and damage forecasting**: Wallop's block no longer incorrectly benefits from Dexterity, while still receiving card-block bonuses (e.g. Paels' Legion), matching the live game.
- **Wish**: Wish options now participate in planning and execute correctly; Strength, Plated Armor, and Gold values match the live game, and option names no longer fall back to raw IDs.
- **Duplicate solvers on non-Watcher runs**: the adapter now releases control promptly when another character is active, leaving the official CombatSolver as the only solver.
- **Card generation and selection parity**: Foreign Influence, Jackpot, Discovery, Splash, and Jack of All Trades now use the correct character pools and random sequence, keeping subsequent generation choices consistent with the live game.
- **Card-name warmup**: fixed generated/placeholder cards causing warmup errors or raw-ID display.

## Compatibility

- Keep the official CombatSolver enabled alongside this adapter.
- Requires Watcher 0.10.22+, CombatSolver 1.1.1, and STS2-RitsuLib 0.6.16+.
- Game version: v0.115.0 (public-beta).

## Known limitations

- The adapter may need updates when the official CombatSolver changes.
- Single-player only; multiplayer is untested.
- Other gameplay-changing mods are not supported.
- Some Watcher card interactions may still be uncovered; please attach logs when reporting issues.

## Manual installation

Download `CombatSolverWatcher-1.1.3.zip` and extract it to `Slay the Spire 2/mods/CombatSolverWatcher/`.
