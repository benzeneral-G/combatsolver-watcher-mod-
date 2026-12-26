using System.Reflection;
using System.Runtime.Loader;
using HarmonyLib;

namespace CombatSolver;

/// <summary>
/// 观者局对官方 CombatSolver 的兜底拦截：覆盖层显示、回合开始、连续监控、搜索入口。
/// 即使官方静态开关切换没有命中游戏实际加载的那份 Assembly（例如 ALC 里有同名副本），
/// 观者局也不会再出现官方界面，官方也不会再发起搜索。
/// 这是独立 Harmony 补丁：失败只记日志，不让 ApplyRequiredPatcher 把整个 Mod 停用。
/// </summary>
internal static class OfficialOverlaySuppressionPatch
{
    private const string HarmonyId = "CombatSolverWatcher.official-overlay-suppression";
    private static readonly HashSet<MethodBase> PatchedMethods = [];
    private static Harmony? _harmony;
    private static MethodInfo? _prefixMethod;

    internal static void Install()
    {
        if (!OfficialSolverBridge.TryPrepareOverlay() || OfficialSolverBridge.ResolvedAssembly is not { } assembly)
        {
            Entry.Logger.Info(
                "[CombatSolverWatcher/Gate] official suppression patches skipped: official assembly not resolved.");
            return;
        }

        Type? controller = assembly.GetType("CombatSolver.SolverController", throwOnError: false);
        Type? entry = assembly.GetType("CombatSolver.Entry", throwOnError: false);
        Type? setup = assembly.GetType("CombatSolver.PlayerTurnSetupCoordinator", throwOnError: false);
        PatchIfPresent(OfficialSolverBridge.OverlayType, "ShowLayer", 0);
        PatchIfPresent(controller, "RequestSearch", 4);
        PatchIfPresent(controller, "MonitorCombatPresence", 0);
        PatchIfPresent(entry, "OnTurnStarted", 1);
        PatchIfPresent(setup, "TryInterceptSetup", 5);
        PatchIfPresent(setup, "TryInterceptAutoPrePlay", 6);
    }

    private static void PatchIfPresent(Type? type, string methodName, int parameterCount)
    {
        if (type is null)
            return;
        MethodInfo? method = type
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Name, methodName, StringComparison.Ordinal)
                && candidate.GetParameters().Length == parameterCount);
        if (method is null)
        {
            Entry.Logger.Info(
                $"[CombatSolverWatcher/Gate] official patch skipped: {type.FullName}.{methodName}/{parameterCount} not found.");
            return;
        }
        if (PatchedMethods.Contains(method))
            return;

        try
        {
            _harmony ??= new Harmony(HarmonyId);
            _prefixMethod ??= typeof(OfficialOverlaySuppressionPatch).GetMethod(
                nameof(SkipWhenWatcherActive),
                BindingFlags.Public | BindingFlags.Static);
            _harmony.Patch(method, prefix: new HarmonyMethod(_prefixMethod));
            PatchedMethods.Add(method);
            Assembly? declaring = method.DeclaringType?.Assembly;
            AssemblyLoadContext? context = declaring is null ? null : AssemblyLoadContext.GetLoadContext(declaring);
            Entry.Logger.Info(
                $"[CombatSolverWatcher/Gate] official patch applied: {type.FullName}.{methodName} " +
                $"(assembly={declaring?.Location ?? "?"} alc={context?.Name ?? "default"}).");
        }
        catch (Exception ex)
        {
            // 拦截失败只是可能重新出现官方界面/继续空转；观者内核仍由分流逻辑继续工作。
            Entry.Logger.Warn(
                $"[CombatSolverWatcher/Gate] official patch failed: {type.FullName}.{methodName}: {ex}");
        }
    }

    // 返回 false 跳过官方方法；非观者局放行原逻辑。
    public static bool SkipWhenWatcherActive() => !WatcherRunGate.Active;
}
