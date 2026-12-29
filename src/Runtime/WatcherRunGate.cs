using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Runs;

namespace CombatSolver;

/// <summary>
/// 过渡期按角色分流：观者局由本 Mod 内嵌内核接管，其他角色局交还官方 CombatSolver。
/// 两个 Mod 同时启用时，只有一个运行时处理当前跑局；本类不替换官方任何文件。
/// </summary>
internal static class WatcherRunGate
{
    private const string WatcherCharacterId = "WATCHER";

    /// <summary>当前是否由本 Mod 的内置内核接管求解。</summary>
    internal static bool Active { get; private set; }

    internal static bool IsWatcherRun(IRunState? run)
    {
        if (run is null)
            return false;
        // 单人局优先读取 run 自己的玩家，避免上一局/旧 LocalContext 仍指向观者，
        // 导致切到其他角色后本 Mod 继续接管。
        if (run.Players.Count == 1)
            return string.Equals(run.Players[0].Character.Id.Entry, WatcherCharacterId, StringComparison.Ordinal);
        MegaCrit.Sts2.Core.Entities.Players.Player? me = LocalContext.GetMe(run);
        return me is not null
            && string.Equals(me.Character.Id.Entry, WatcherCharacterId, StringComparison.Ordinal);
    }

    internal static void RefreshCurrent()
    {
        RunManager? manager = RunManager.Instance;
        if (manager is not null)
            Refresh(manager.State);
    }

    /// <summary>
    /// 根据当前跑局角色切换两套运行时。应只在主线程（跑局启动、战斗开始）调用。
    /// </summary>
    internal static void Refresh(IRunState? run)
    {
        bool active = IsWatcherRun(run);
        if (active == Active)
            return;

        if (active)
        {
            if (!Entry.RuntimeUsable)
            {
                OfficialSolverBridge.Restore();
                return;
            }
            OfficialSolverBridge.Suppress();
            // 首次激活时再装一次官方覆盖层拦截；此时 ModManager 已能给出游戏真正使用的官方 Assembly。
            OfficialOverlaySuppressionPatch.Install();
            Active = true;
            Entry.SetRuntimeEnabled(true);
            Entry.Logger.Info(
                "[CombatSolverWatcher/Gate] character=WATCHER runtime=embedded_kernel official=suppressed");
        }
        else
        {
            Active = false;
            Entry.SetRuntimeEnabled(false);
            OfficialSolverBridge.Restore();
            Entry.Logger.Info(
                "[CombatSolverWatcher/Gate] character=non_watcher runtime=inactive official=authoritative");
        }
    }
}

/// <summary>
/// 只通过反射操作官方 CombatSolver 的进程内开关：
/// 暂时让官方运行时休眠、并在非观者跑局恢复，避免两套补丁同时接管同一个战斗。
/// 不引用官方程序集，官方更新时最多退化为“找不到开关”并写日志。
/// </summary>
internal static class OfficialSolverBridge
{
    private const string OfficialAssemblyName = "CombatSolver";
    private const string OfficialEntryType = "CombatSolver.Entry";
    private const string OfficialControllerType = "CombatSolver.SolverController";

    private static bool _resolved;
    private static bool _captured;
    private static bool _missingLogged;
    private static Assembly? _officialAssembly;
    private static PropertyInfo? _enabledProperty;
    private static MethodInfo? _enabledSetter;
    private static FieldInfo? _disabledField;
    private static MethodInfo? _resetMethod;
    private static Type? _overlayType;
    private static MethodInfo? _hideMethod;
    private static MethodInfo? _showLayerMethod;
    private static bool _originalEnabled = true;
    private static bool _originalDisabled;
    private static string _resolutionSource = "unresolved";

    internal static Assembly? ResolvedAssembly => _officialAssembly;
    internal static Type? OverlayType => _overlayType;
    internal static bool OverlayAvailable => _overlayType is not null;
    internal static bool OverlaySuppressionAvailable => _showLayerMethod is not null;
    internal static MethodInfo? ShowLayerMethod => _showLayerMethod;

    internal static void Suppress()
    {
        if (!TryResolve())
            return;
        Capture();
        SetEnabled(false);
        SetDisabled(true);
        // 清掉官方上一场残留的搜索与覆盖层；避免两套界面在观者局同时可见。
        _resetMethod?.Invoke(null, ["watcher_handoff"]);
        HideOverlay();
        LogState("suppressed");
    }

    /// <summary>强制隐藏官方求解器覆盖层；只在我们接管观者局时调用。</summary>
    internal static void HideOverlay()
    {
        TryPrepareOverlay();
        _hideMethod?.Invoke(null, null);
    }

    /// <summary>解析官方覆盖层类型与 Hide 方法；供 ShowLayer 补丁和强制隐藏使用。</summary>
    internal static bool TryPrepareOverlay()
    {
        if (_overlayType is not null && _hideMethod is not null)
            return true;
        if (!TryResolve() || _officialAssembly is null)
            return false;
        Type? overlay = _officialAssembly.GetType("CombatSolver.SolverOverlay", throwOnError: false);
        if (overlay is null)
            return false;
        _overlayType = overlay;
        _hideMethod = overlay.GetMethod(
            "Hide",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);
        _showLayerMethod = overlay.GetMethod(
            "ShowLayer",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);
        return _hideMethod is not null;
    }

    internal static void Restore()
    {
        if (!TryResolve() || !_captured)
            return;
        SetEnabled(_originalEnabled);
        SetDisabled(_originalDisabled);
        LogState("restored");
    }

    /// <summary>启动时探测官方开关是否可用，便于在日志中确认共存层状态。</summary>
    internal static void LogResolution()
    {
        if (TryResolve())
        {
            bool overlay = TryPrepareOverlay();
            AssemblyLoadContext? context = _officialAssembly is { } asm ? AssemblyLoadContext.GetLoadContext(asm) : null;
            Entry.Logger.Info(
                $"[CombatSolverWatcher/Gate] official_handoff=ready switches=Entry.Enabled," +
                $"SolverController._solverDisabled overlay_patch={(overlay ? "ready" : "missing")} " +
                $"assembly={_officialAssembly?.Location ?? "?"} alc={context?.Name ?? "default"} " +
                $"asm_id={(_officialAssembly is { } a ? RuntimeHelpers.GetHashCode(a) : 0)} " +
                $"source={_resolutionSource} enabled={ReadEnabled()} solver_disabled={ReadDisabled()}");
        }
    }

    /// <summary>
    /// 优先拿游戏 ModManager 实际加载的官方 Assembly。
    /// 各 Mod 可能位于不同 AssemblyLoadContext；按程序集名乱扫可能拿到同名副本，
    /// 结果就是改到一个游戏并未使用的静态字段上。
    /// </summary>
    private static Assembly? FindLoadedModAssembly()
    {
        try
        {
            FieldInfo? assembliesField = typeof(Mod).GetField(
                "assemblies",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (assembliesField is null)
                return null;
            foreach (Mod mod in ModManager.GetLoadedMods())
            {
                if (assembliesField.GetValue(mod) is not IEnumerable<Assembly> assemblies)
                    continue;
                foreach (Assembly candidate in assemblies)
                {
                    if (string.Equals(candidate.GetName().Name, OfficialAssemblyName, StringComparison.Ordinal))
                        return candidate;
                }
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Info(
                $"[CombatSolverWatcher/Gate] ModManager assembly lookup failed: {ex.GetType().Name}: {ex.Message}");
        }
        return null;
    }

    private static void LogState(string tag)
    {
        Entry.Logger.Info(
            $"[CombatSolverWatcher/Gate] official_state={tag} source={_resolutionSource} " +
            $"enabled={ReadEnabled()} solver_disabled={ReadDisabled()} " +
            $"assembly={_officialAssembly?.Location ?? "?"}");
    }

    private static bool? ReadEnabled()
        => _enabledProperty?.GetValue(null) as bool?;

    private static bool? ReadDisabled()
        => _disabledField?.GetValue(null) as bool?;

    private static bool TryResolve()
    {
        // ModManager 的登记是权威：初始化早期可能只有兜底实例，等它可用后要切换过去，
        // 否则会改写一个游戏并未使用的同名静态字段。
        Assembly? assembly = FindLoadedModAssembly();
        if (assembly is not null && !ReferenceEquals(assembly, _officialAssembly))
        {
            _resolved = false;
            _captured = false;
            _overlayType = null;
            _hideMethod = null;
            _showLayerMethod = null;
            _officialAssembly = assembly;
            _resolutionSource = "mod_manager";
        }
        if (_resolved)
            return true;

        if (assembly is null)
        {
            // 兜底：某些加载路径下 ModManager 尚未登记；按程序集名找已加载实例。
            foreach (Assembly candidate in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (string.Equals(candidate.GetName().Name, OfficialAssemblyName, StringComparison.Ordinal))
                {
                    assembly = candidate;
                    _resolutionSource = "appdomain";
                    break;
                }
            }
        }
        if (assembly is null)
        {
            try
            {
                assembly = Assembly.Load(new AssemblyName(OfficialAssemblyName));
                _resolutionSource = "assembly_load";
            }
            catch
            {
                // 官方 Mod 未加载时由内嵌内核单独负责观者局；不要吞掉后面的正常流程。
            }
        }
        if (assembly is null)
        {
            LogMissingOnce("official CombatSolver assembly not loaded");
            return false;
        }
        _officialAssembly = assembly;

        Type? entry = assembly.GetType(OfficialEntryType, throwOnError: false);
        Type? controller = assembly.GetType(OfficialControllerType, throwOnError: false);
        PropertyInfo? enabled = entry?.GetProperty("Enabled", BindingFlags.Public | BindingFlags.Static);
        MethodInfo? enabledSetter = enabled?.GetSetMethod(nonPublic: true);
        FieldInfo? disabled = controller?.GetField("_solverDisabled", BindingFlags.NonPublic | BindingFlags.Static);
        MethodInfo? reset = controller?.GetMethod(
            "Reset",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(string)],
            modifiers: null);
        if (enabledSetter is null || disabled is null)
        {
            LogMissingOnce("official CombatSolver coexistence switches not found");
            return false;
        }

        _enabledProperty = enabled;
        _enabledSetter = enabledSetter;
        _disabledField = disabled;
        _resetMethod = reset;
        _resolved = true;
        return true;
    }

    private static void Capture()
    {
        if (_captured)
            return;
        _captured = true;
        _originalEnabled = _enabledProperty?.GetValue(null) is bool enabled ? enabled : true;
        _originalDisabled = _disabledField?.GetValue(null) is bool disabled ? disabled : false;
    }

    private static void SetEnabled(bool enabled)
        => _enabledSetter?.Invoke(null, [enabled]);

    private static void SetDisabled(bool disabled)
        => _disabledField?.SetValue(null, disabled);

    private static void LogMissingOnce(string reason)
    {
        if (_missingLogged)
            return;
        _missingLogged = true;
        Entry.Logger.Info($"[CombatSolverWatcher/Gate] {reason}; embedded kernel continues without official handoff.");
    }
}
