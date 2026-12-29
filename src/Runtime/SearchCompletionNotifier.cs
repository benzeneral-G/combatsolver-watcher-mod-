namespace CombatSolver;

internal enum SearchCompletionNotificationKind
{
    Succeeded,
    Failed,
    Canceled,
    Stale,
}

/// <summary>
/// Search-completion notifications are intentionally disabled in the Workshop build.
/// The previous implementation used Win32 shell/user32 P/Invoke, which is not allowed
/// in a Workshop submission. The solver already shows completion state in its in-game
/// overlay, so no external notification is required.
/// </summary>
internal static class SearchCompletionNotifier
{
    internal static int RequestCountForTesting => 0;
    internal static int NativeNotificationCountForTesting => 0;

    public static void Notify(SearchCompletionNotificationKind kind)
    {
        // Intentionally no-op. Keep the method for existing call sites/tests.
        _ = kind;
    }

    internal static bool ShouldNotifyForTesting(
        bool enabled,
        SolverSearchCompletionNotificationMode mode,
        bool gameForeground)
        => ShouldNotify(enabled, mode, gameForeground);

    private static bool ShouldNotify(
        bool enabled,
        SolverSearchCompletionNotificationMode mode,
        bool gameForeground)
        => enabled
           && (mode == SolverSearchCompletionNotificationMode.Always || !gameForeground);
}
