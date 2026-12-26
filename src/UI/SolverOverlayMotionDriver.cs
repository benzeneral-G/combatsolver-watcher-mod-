using Godot;
using Godot.NativeInterop;

namespace CombatSolver;

// Lives under the overlay layer so it is freed with it; drives per-frame easing of the search
// readouts that otherwise only change when a progress report arrives.
internal sealed partial class SolverOverlayMotionDriver : Node
{
    private static class GeneratedMethodName
    {
        public static readonly StringName _Process = "_Process";
    }

    protected override bool HasGodotClassMethod(in godot_string_name method)
    {
        if (method == GeneratedMethodName._Process)
            return true;
        return base.HasGodotClassMethod(in method);
    }

    public static List<Godot.Bridge.MethodInfo> GetGodotMethodList()
    {
        List<Godot.Bridge.PropertyInfo> deltaArgs =
        [
            new((Godot.Variant.Type)3, "delta", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false),
        ];
        Godot.Bridge.PropertyInfo nilResult =
            new((Godot.Variant.Type)0, "", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false);
        return
        [
            new Godot.Bridge.MethodInfo(new StringName("_Process"), nilResult, (Godot.MethodFlags)0, deltaArgs, null),
        ];
    }

    protected override bool InvokeGodotClassMethod(
        in godot_string_name method,
        NativeVariantPtrArgs args,
        out godot_variant ret)
    {
        if (method == GeneratedMethodName._Process && args.Count == 1)
        {
            _Process(VariantUtils.ConvertTo<double>(args[0]));
            ret = default;
            return true;
        }
        return base.InvokeGodotClassMethod(in method, args, out ret);
    }

    public override void _Process(double delta)
        => SolverOverlay.AdvanceSearchReadouts(delta);
}
