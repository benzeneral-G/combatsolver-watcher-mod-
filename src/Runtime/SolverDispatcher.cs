using System.Collections.Concurrent;
using System.Diagnostics;
using Godot;
using Godot.NativeInterop;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes;

namespace CombatSolver;

/// <summary>鍚庡彴绾跨▼鍙叆闃燂紱鎵€鏈?Godot銆佹垬鏂楃姸鎬佸啓鍏ュ拰 UI 鏇存柊閮藉湪杩欓噷鍥炲埌涓荤嚎绋嬫墽琛屻€?/summary>
internal sealed partial class SolverDispatcher : Node
{
    private static readonly ConcurrentQueue<Action> Queue = new();
    private static SolverDispatcher? _instance;
    private long _lastProcessTimestamp;

    public static void Ensure(NGame host)
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
            return;
        _instance = new SolverDispatcher { Name = "CombatSolverDispatcher" };
        host.AddChild(_instance);
#if ENABLE_PERFORMANCE_RECORDING
        PerformanceRecording.Start(host);
#endif
        OnlinePresence.Start(host);
        _instance.SetProcess(true);
    }

    public static void Post(Action action)
    {
        Queue.Enqueue(action);
    }

    // Offline builds do not run Godot.NET.Sdk's source generator. Without these generated
    // dispatchers, Godot never calls a C# Node override such as _Process.
    private static class GeneratedMethodName
    {
        public static readonly StringName Ensure = "Ensure";
        public static readonly StringName _Process = "_Process";
        public static readonly StringName _ExitTree = "_ExitTree";
    }

    protected override bool HasGodotClassMethod(in godot_string_name method)
    {
        if (method == GeneratedMethodName.Ensure || method == GeneratedMethodName._Process || method == GeneratedMethodName._ExitTree)
            return true;
        return base.HasGodotClassMethod(in method);
    }

    public static List<Godot.Bridge.MethodInfo> GetGodotMethodList()
    {
        List<Godot.Bridge.MethodInfo> methods = new(2);
        List<Godot.Bridge.PropertyInfo> deltaArgs =
        [
            new((Godot.Variant.Type)3, "delta", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false),
        ];
        Godot.Bridge.PropertyInfo voidResult =
            new((Godot.Variant.Type)0, "", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false);
        methods.Add(new Godot.Bridge.MethodInfo(
            new StringName("_Process"),
            voidResult,
            (Godot.MethodFlags)0,
            deltaArgs,
            null));
        methods.Add(new Godot.Bridge.MethodInfo(
            new StringName("_ExitTree"),
            voidResult,
            (Godot.MethodFlags)1,
            null,
            null));
        return methods;
    }

    public static List<Godot.Bridge.PropertyInfo> GetGodotPropertyList() => new();

    protected override bool InvokeGodotClassMethod(
        in godot_string_name method,
        NativeVariantPtrArgs args,
        out godot_variant ret)
    {
        if (method == GeneratedMethodName.Ensure && args.Count == 1)
        {
            Ensure(VariantUtils.ConvertTo<NGame>(args[0]));
            ret = default;
            return true;
        }
        if (method == GeneratedMethodName._Process && args.Count == 1)
        {
            _Process(VariantUtils.ConvertTo<double>(args[0]));
            ret = default;
            return true;
        }
        if (method == GeneratedMethodName._ExitTree && args.Count == 0)
        {
            _ExitTree();
            ret = default;
            return true;
        }
        return base.InvokeGodotClassMethod(in method, args, out ret);
    }

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
#if ENABLE_PERFORMANCE_RECORDING
        long allocated = PerformanceRecording.Enabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
#endif
        if (_lastProcessTimestamp != 0)
            SolverController.ObserveMainThreadFrameGap(Stopwatch.GetElapsedTime(_lastProcessTimestamp, now));
        _lastProcessTimestamp = now;
        while (Queue.TryDequeue(out Action? action))
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Entry.Logger.Error($"[CombatSolver/Test] MAIN_THREAD_CALLBACK_FAILURE exception={ex}");
                Godot.GD.PrintErr($"[CombatSolver] MAIN_THREAD_CALLBACK_FAILURE {ex}");
            }
        }
        // 闅旂 worker 鏄棤澶磋繘绋嬶細瀹冨彧璺戞ā鎷燂紝涓嶆壙杞界帺瀹跺彲瑙佺殑鎴樻枟 UI銆?        // 缂鸿繖閬撳畧鍗椂锛寃orker 閲屼篃浼氳蛋鍒?MonitorCombatPresence 鈫?ShowRetainedOrManualReady
        // 鈫?SolverOverlay.EnsureCreated 鈫?Create 鈫?new SolverGrowthStrategyPanel()锛?        // 鍦ㄦ棤澶寸幆澧冮噷鏋勯€?UI 闈㈡澘浼氳杩涚▼浠?exit code 1 閫€鍑猴紝鐖惰繘绋嬮殢鍗冲湪
        // "exited with code 1 before becoming reusable" 涓婂け璐ワ紝骞剁暀涓嬭閿佷綇鐨勯暅鍍?鈥斺€?        // 璇ョ埗杩涚▼姝ゅ悗鍐嶄篃鏃犳硶鍋氫换浣曢鎴橀鎶ワ紝鍙兘閲嶅惎娓告垙銆?        if (!Entry.IsPreCombatWorker)
        {
            SolverController.MonitorCombatPresence();
            SolverController.RefreshSearchProgress();
            if (!CombatManager.Instance.IsInProgress)
                SolverDisplayNames.WarmUpNextBatch();
        }
#if ENABLE_PERFORMANCE_RECORDING
        if (PerformanceRecording.Enabled)
            PerformanceRecording.Dispatcher(Stopwatch.GetElapsedTime(now).TotalMilliseconds,
                GC.GetAllocatedBytesForCurrentThread() - allocated);
#endif
    }

    public override void _ExitTree()
    {
        SolverController.Reset("host_exit");
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }
}
