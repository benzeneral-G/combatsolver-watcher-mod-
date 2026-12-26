namespace CombatSolver.HotKernel;

/// <summary>
/// Helpers for the primary card enchantment plus the temporary enchantment stack used by
/// Watcher's DrawTalisman. Extras are stored in <see cref="HotColdSidecar.ExtraEnchantments"/>.
/// </summary>
internal static class HotEnchantmentRuntime
{
    public static bool HasEnchantment(in HotCard card, HotRules rules, HotColdSidecar? cold, HotEnchantmentId kind)
    {
        if (card.EnchId != 0 && card.EnchId < rules.Enchantments.Length
            && rules.Enchantments[card.EnchId].EnchantmentId == kind)
        {
            return true;
        }
        byte defId = rules.GetEnchantmentDefId(kind);
        return defId != 0 && HotColdSidecar.HasExtraEnchantment(cold, card.CardUid, defId);
    }

    public static bool HasEnchantmentDefId(in HotCard card, HotColdSidecar? cold, byte enchDefId)
        => card.EnchId == enchDefId || HotColdSidecar.HasExtraEnchantment(cold, card.CardUid, enchDefId);

    public static bool HasExtrasForCard(HotColdSidecar? cold, ushort cardUid)
    {
        if (cardUid == 0 || cold?.ExtraEnchantments is not { Length: > 0 } extras)
            return false;
        for (int i = 0; i < extras.Length; i++)
        {
            if (extras[i].CardUid == cardUid)
                return true;
        }
        return false;
    }
}
