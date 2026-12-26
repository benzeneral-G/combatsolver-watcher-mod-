using Godot;
using Godot.NativeInterop;

namespace CombatSolver;

// Route items wrap as units; a loop can also wrap its own actions. Keep the
// minimum width independent of the loop's preferred single-line width.
internal sealed partial class SolverRouteActionFlow : Container
{
    private static class GeneratedMethodName
    {
        public static readonly StringName _GetMinimumSize = "_GetMinimumSize";
        public static readonly StringName _Notification = "_Notification";
    }

    protected override bool HasGodotClassMethod(in godot_string_name method)
    {
        if (method == GeneratedMethodName._GetMinimumSize || method == GeneratedMethodName._Notification)
            return true;
        return base.HasGodotClassMethod(in method);
    }

    public static List<Godot.Bridge.MethodInfo> GetGodotMethodList()
    {
        Godot.Bridge.PropertyInfo vectorResult =
            new((Godot.Variant.Type)5, "", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false);
        Godot.Bridge.PropertyInfo nilResult =
            new((Godot.Variant.Type)0, "", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false);
        List<Godot.Bridge.PropertyInfo> notificationArgs =
        [
            new((Godot.Variant.Type)2, "what", (Godot.PropertyHint)0, "", (Godot.PropertyUsageFlags)6, false),
        ];
        return
        [
            new Godot.Bridge.MethodInfo(new StringName("_GetMinimumSize"), vectorResult, (Godot.MethodFlags)1, null, null),
            new Godot.Bridge.MethodInfo(new StringName("_Notification"), nilResult, (Godot.MethodFlags)1, notificationArgs, null),
        ];
    }

    protected override bool InvokeGodotClassMethod(
        in godot_string_name method,
        NativeVariantPtrArgs args,
        out godot_variant ret)
    {
        if (method == GeneratedMethodName._GetMinimumSize && args.Count == 0)
        {
            Vector2 minimum = _GetMinimumSize();
            ret = VariantUtils.CreateFrom(minimum);
            return true;
        }
        if (method == GeneratedMethodName._Notification && args.Count == 1)
        {
            _Notification(VariantUtils.ConvertTo<int>(args[0]));
            ret = default;
            return true;
        }
        return base.InvokeGodotClassMethod(in method, args, out ret);
    }

    private float _height;

    public override Vector2 _GetMinimumSize()
    {
        float maxWidth = 0f;
        int childCount = GetChildCount();
        for (int index = 0; index < childCount; index++)
        {
            if (GetChild(index) is Control { Visible: true } child)
                maxWidth = Mathf.Max(maxWidth, child.GetCombinedMinimumSize().X);
        }
        return new Vector2(maxWidth, _height);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        float horizontal = GetThemeConstant("h_separation");
        float vertical = GetThemeConstant("v_separation");
        float x = 0, y = 0, lineHeight = 0;
        int childCount = GetChildCount();
        for (int index = 0; index < childCount; index++)
        {
            if (GetChild(index) is not Control { Visible: true } child)
                continue;
            Vector2 minimum = child.GetCombinedMinimumSize();
            float preferredWidth;
            float layoutHeight;

            if (child is SolverLoopGroup loop)
            {
                float remainingOnLine = Size.X > 0 ? Size.X - x : float.PositiveInfinity;
                if (x > 0 && loop.NaturalWidth > remainingOnLine)
                {
                    x = 0;
                    y += lineHeight + vertical;
                    lineHeight = 0;
                }

                float availableWidth = Size.X > 0 ? Size.X - x : float.PositiveInfinity;
                Vector2 dimensions = loop.GetWrappedDimensions(availableWidth);
                preferredWidth = dimensions.X;
                layoutHeight = dimensions.Y;
            }
            else
            {
                preferredWidth = minimum.X;
                layoutHeight = minimum.Y;
            }

            float width = Mathf.Max(minimum.X, Mathf.Min(preferredWidth, Size.X > 0 ? Size.X : preferredWidth));
            if (x > 0 && Size.X > 0 && x + width > Size.X)
            {
                x = 0;
                y += lineHeight + vertical;
                lineHeight = 0;
            }
            FitChildInRect(child, new Rect2(x, y, width, layoutHeight));
            x += width + horizontal;
            lineHeight = Mathf.Max(lineHeight, layoutHeight);

            if (child is SolverLoopGroup && layoutHeight > SolverUiTokens.Size.ActionPillHeight)
            {
                x = 0;
                y += lineHeight + vertical;
                lineHeight = 0;
            }
        }
        float height = y + lineHeight;
        if (!Mathf.IsEqualApprox(_height, height))
        {
            _height = height;
            UpdateMinimumSize();
        }
    }
}
