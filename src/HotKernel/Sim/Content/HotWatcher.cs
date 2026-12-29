using CombatSolver.Engine.Common;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace CombatSolver.HotKernel;

/// <summary>
/// Watcher (mod) mechanics. First vertical slice: stance state machine, Mantra/Divinity entry,
/// starter deck (Strike/Defend/Eruption/Vigilance), stance-change cards (Crescendo/Tranquility),
/// Miracle and Mantra cards (Prostrate/Worship).
/// </summary>
internal static class HotWatcher
{
    // Exact order of WatcherEnchantStack.RandomPool after filtering ModelDb.DebugEnchantments
    // (deprecated, excluded, OnEnchant/OnPlay overrides).
    private static readonly HotEnchantmentId[] DrawTalismanEnchantments =
    [
        HotEnchantmentId.Glam,
        HotEnchantmentId.Instinct,
        HotEnchantmentId.Nimble,
        HotEnchantmentId.PerfectFit,
        HotEnchantmentId.Sharp,
        HotEnchantmentId.Slither,
        HotEnchantmentId.SlumberingEssence,
        HotEnchantmentId.Spiral,
        HotEnchantmentId.Vigorous,
    ];

    internal enum Stance : byte
    {
        None = 0,
        Calm = 1,
        Wrath = 2,
        Divinity = 3,
    }

    public static bool TryExecuteCustomCard(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        ushort cardDefId,
        ref HotCard card,
        int targetEnemySlot,
        out HotStepResult result)
    {
        result = default;
        if (cardDefId == 0 || cardDefId >= rules.Cards.Length)
            return false;

        HotCardDef def = rules.Cards[cardDefId];
        HotCustomCardId cardId = def.CardId;
        HotRules? prevRules = HotPiles.PushActiveRules(rules);
        try
        {
            return ExecuteCard(ref s, ref cold, rules, scratch, cardDefId, def, cardId, card, targetEnemySlot, out result);
        }
        finally
        {
            HotPiles.PopActiveRules(prevRules);
        }
    }

    private static bool ExecuteCard(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        ushort cardDefId,
        HotCardDef def,
        HotCustomCardId cardId,
        HotCard card,
        int targetEnemySlot,
        out HotStepResult result)
    {
        result = default;
        switch (cardId)
        {
            case HotCustomCardId.WatcherStrike_P:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherDefend_P:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                break;

            case HotCustomCardId.WatcherEruption_P:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                break;

            case HotCustomCardId.WatcherVigilance:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherCrescendo:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                break;

            case HotCustomCardId.WatcherTranquility:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherMiracle:
                HotCombatEngine.GainEnergy(ref s, rules, HotCombatEngine.GetNamedVarInt(in card, def, "Energy", 1));
                break;

            case HotCustomCardId.WatcherProstrate:
            {
                int mantra = HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", def.GetMagic(card.UpgradeLevel));
                GainMantra(ref s, ref cold, rules, scratch, mantra);
                if (!scratch.NeedsChoice)
                    GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                break;
            }

            case HotCustomCardId.WatcherWorship:
                GainMantra(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", def.GetMagic(card.UpgradeLevel)));
                break;

            case HotCustomCardId.WatcherEmptyFist:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.None);
                break;

            case HotCustomCardId.WatcherEmptyBody:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.None);
                break;

            case HotCustomCardId.WatcherEmptyMind:
                HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2), fromHandDraw: false);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.None);
                break;

            case HotCustomCardId.WatcherHalt:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice && CurrentStance(in s, rules) == Stance.Wrath)
                    GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 9));
                break;

            case HotCustomCardId.WatcherInnerPeace:
                if (CurrentStance(in s, rules) == Stance.Calm)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3), fromHandDraw: false);
                else
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherProtect:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                break;

            case HotCustomCardId.WatcherConsecrate:
            {
                int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
                HotCombatEngine.ExecuteDealerAllEnemiesAttack(
                    ref s, ref cold, rules, scratch,
                    dealerSlot: 0, cardIdx: playIdx, cardDefId: cardDefId,
                    baseDamage: def.GetDamage(card.UpgradeLevel, card.Var0Delta), hits: 1, powered: true);
                break;
            }

            case HotCustomCardId.WatcherFlyingSleeves:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 2);
                break;

            case HotCustomCardId.WatcherFearNoEvil:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && HotCombatEngine.IsEnemyIntendingToAttack(in s, rules, targetEnemySlot))
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherInsight:
                HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2), fromHandDraw: false);
                break;

            case HotCustomCardId.WatcherSmite:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherCarveReality:
            {
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                {
                    ushort smiteId = rules.GetCardDefId(HotCustomCardId.WatcherSmite);
                    if (smiteId != 0)
                        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, smiteId, HotPileKind.Hand, dstOffset: -1, upgraded: false, createdByPlayer: true);
                }
                break;
            }

            case HotCustomCardId.WatcherEvaluate:
            {
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                {
                    ushort insightId = rules.GetCardDefId(HotCustomCardId.WatcherInsight);
                    if (insightId != 0)
                        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, insightId, HotPileKind.Draw, dstOffset: -2, upgraded: false, createdByPlayer: true);
                }
                break;
            }

            case HotCustomCardId.WatcherThirdEye:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    Scry(ref s, ref cold, rules, scratch, card.CardDefId, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3));
                break;

            case HotCustomCardId.WatcherJustLucky:
                Scry(ref s, ref cold, rules, scratch, card.CardDefId, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 1));
                if (!scratch.NeedsChoice)
                    GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherCutThroughFate:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                    Scry(ref s, ref cold, rules, scratch, card.CardDefId, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2));
                if (!scratch.NeedsChoice)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, 1, fromHandDraw: false);
                break;

            case HotCustomCardId.WatcherFlurryOfBlows:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherBowlingBash:
            {
                int hits = HotCombatEngine.CountLivingEnemies(in s);
                if (hits > 0)
                    Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), hits);
                break;
            }

            case HotCustomCardId.WatcherPray:
                GainMantra(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3));
                if (!scratch.NeedsChoice)
                {
                    ushort insightId = rules.GetCardDefId(HotCustomCardId.WatcherInsight);
                    if (insightId != 0)
                        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, insightId, HotPileKind.Draw, dstOffset: -2, upgraded: false, createdByPlayer: true);
                }
                break;

            case HotCustomCardId.WatcherSpiritShield:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId,
                    HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3) * s.HandCount);
                break;

            case HotCustomCardId.WatcherConclude:
            {
                int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
                HotCombatEngine.ExecuteDealerAllEnemiesAttack(
                    ref s, ref cold, rules, scratch,
                    dealerSlot: 0, cardIdx: playIdx, cardDefId: cardDefId,
                    baseDamage: def.GetDamage(card.UpgradeLevel, card.Var0Delta), hits: 1, powered: true);
                HotCombatEngine.RequestPlayerTurnEnd();
                break;
            }

            case HotCustomCardId.WatcherReachHeaven:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                {
                    ushort violenceId = rules.GetCardDefId(HotCustomCardId.WatcherThroughViolence);
                    if (violenceId != 0)
                        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, violenceId, HotPileKind.Draw, dstOffset: -2, upgraded: false, createdByPlayer: true);
                }
                break;

            case HotCustomCardId.WatcherThroughViolence:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherWheelKick:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2), fromHandDraw: false);
                break;

            case HotCustomCardId.WatcherWeave:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherAlpha:
                AddCardToDraw(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherBeta);
                break;

            case HotCustomCardId.WatcherBeta:
                AddCardToDraw(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherOmega);
                break;

            case HotCustomCardId.WatcherOmega:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherOmegaPower,
                    HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", def.GetMagic(card.UpgradeLevel)), isCardSource: true);
                break;

            case HotCustomCardId.WatcherFollowUp:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && s.Counters[(int)HotCounterSlot.LastPlayedCardType] == 1)
                    HotCombatEngine.GainEnergy(ref s, rules, HotCombatEngine.GetNamedVarInt(in card, def, "Energy", 1));
                break;

            case HotCustomCardId.WatcherSashWhip:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && s.Counters[(int)HotCounterSlot.LastPlayedCardType] == 1
                    && HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot))
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, (byte)(3 + targetEnemySlot), 0, HotPowerId.WeakPower,
                        HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 1), isCardSource: true);
                }
                break;

            case HotCustomCardId.WatcherCrushJoints:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && s.Counters[(int)HotCounterSlot.LastPlayedCardType] == 2
                    && HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot))
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, (byte)(3 + targetEnemySlot), 0, HotPowerId.VulnerablePower,
                        HotCombatEngine.GetNamedVarInt(in card, def, "VulnerablePower", 1), isCardSource: true);
                }
                break;

            case HotCustomCardId.WatcherSanctity:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice && s.Counters[(int)HotCounterSlot.LastPlayedCardType] == 2)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2), fromHandDraw: false);
                break;

            case HotCustomCardId.WatcherBrilliance:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot,
                    def.GetDamage(card.UpgradeLevel, card.Var0Delta) + s.Counters[(int)HotCounterSlot.TotalMantraGainedThisCombat], 1);
                break;

            case HotCustomCardId.WatcherBattleHymn:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherBattleHymnPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherDevotion:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherDevotionPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherForesight:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherForesightPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherStudy:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherStudyPower, 1, isCardSource: true);
                break;

            case HotCustomCardId.WatcherLikeWater:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherLikeWaterPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherMentalFortress:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherMentalFortressPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherNirvana:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherNirvanaPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherRushdown:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherRushdownPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherSimmeringFury:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherSimmeringFuryPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherDevaForm:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherDevaPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherFasting2:
            {
                int amount = HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3);
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StrengthPower, amount, isCardSource: true);
                if (!scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.DexterityPower, amount, isCardSource: true);
                if (!scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherEnergyDownPower, 1, isCardSource: true);
                break;
            }

            case HotCustomCardId.WatcherWreathOfFlame:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.VigorPower,
                    HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 5), isCardSource: true);
                break;

            case HotCustomCardId.WatcherCataclysm:
            {
                int hits = HotCombatEngine.GetNamedVarInt(in card, def, "Repeat", 2);
                int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
                HotCombatEngine.ExecuteDealerAllEnemiesAttack(
                    ref s, ref cold, rules, scratch,
                    dealerSlot: 0, cardIdx: playIdx, cardDefId: cardDefId,
                    baseDamage: def.GetDamage(card.UpgradeLevel, card.Var0Delta), hits: hits, powered: true);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                break;
            }

            case HotCustomCardId.WatcherIndignation:
                if (CurrentStance(in s, rules) == Stance.Wrath)
                {
                    HotCombatEngine.ApplyPowerToAllLivingEnemies(ref s, ref cold, rules, scratch, HotPowerId.VulnerablePower,
                        HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3), isCardSource: true);
                }
                else
                {
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                }
                break;

            case HotCustomCardId.WatcherDeceiveReality:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    AddCardToHand(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSafety);
                break;

            case HotCustomCardId.WatcherSafety:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                break;

            case HotCustomCardId.WatcherScrawl_P:
            {
                int maxHand = s.MaxHandSize > 0 ? s.MaxHandSize : 10;
                int drawCount = maxHand - s.HandCount;
                if (drawCount > 0)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, drawCount, fromHandDraw: false);
                break;
            }

            case HotCustomCardId.WatcherRagnarok:
            {
                int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
                HotCombatEngine.ExecuteRandomEnemiesAttack(
                    ref s, ref cold, rules, scratch, playIdx,
                    def.GetDamage(card.UpgradeLevel, card.Var0Delta),
                    HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 5), powered: true);
                break;
            }

            case HotCustomCardId.WatcherJudgment:
                if (HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot)
                    && s.Enemies[targetEnemySlot].Vital.CurrentHp <= HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 30))
                {
                    HotCombatEngine.KillCreature(ref s, ref cold, rules, scratch, (byte)(3 + targetEnemySlot), force: false, sourceCardDefId: cardDefId, sourceCardUid: card.CardUid);
                }
                break;

            case HotCustomCardId.WatcherPressurePoints:
                if (HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot))
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, (byte)(3 + targetEnemySlot), 0, HotPowerId.WatcherMarkPower,
                        HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 8), isCardSource: true);
                    if (!scratch.NeedsChoice)
                    {
                        for (int e = 0; e < s.EnemyCount; e++)
                        {
                            if ((s.Enemies[e].Vital.Flags & HotCreatureFlags.Alive) == 0)
                                continue;
                            int mark = HotCombatEngine.GetPowerAmountById(in s, rules, (byte)(3 + e), HotPowerId.WatcherMarkPower);
                            if (mark > 0)
                            {
                                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot: 0, targetSlot: (byte)(3 + e),
                                    baseDamage: mark, isPoweredAttack: false, isUnblockable: true);
                                if (scratch.NeedsChoice)
                                    break;
                            }
                        }
                    }
                }
                break;

            case HotCustomCardId.WatcherTantrum:
            {
                int hits = HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 3);
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), hits);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                if (!scratch.NeedsChoice)
                {
                    int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
                    if (playIdx >= 0)
                    {
                        int offset = HotRng.NextInt(ref s.Rng[(int)HotRngStream.Shuffle], s.DrawCount + 1);
                        HotPiles.MoveCard(ref s, playIdx, HotPileKind.Draw, offset);
                    }
                }
                break;
            }

            case HotCustomCardId.WatcherMeditate:
            {
                if (s.DiscardCount > 0)
                {
                    // WatcherMeditate uses FromSimpleGrid(min = max = min(MagicNumber, discard pile size));
                    // it must select exactly that many (no hand-space cap in the mod implementation).
                    int maxPick = Math.Min(HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 1), (int)s.DiscardCount);
                    maxPick = Math.Min(maxPick, HotLimits.MaxChoicesPerAction);
                    if (maxPick > 0)
                    {
                        Span<ushort> picked = stackalloc ushort[HotLimits.MaxChoicesPerAction];
                        int pickedCount = 0;
                        // Required multi-pick, same shape as the base game's Prepared/HiddenDaggers:
                        // each step picks one, the materializer merges the group into one PlanCardChoice.
                        scratch.BeginChoiceGroup(HotChoiceGroupFlags.Unordered | HotChoiceGroupFlags.MultiPick);
                        for (int i = 0; i < maxPick; i++)
                        {
                            if (!HotCombatEngine.RequestChoiceExcluding(ref s, scratch, HotChoiceKind.DiscardPile, cardDefId, 1, 1,
                                    picked[..pickedCount], out HotChoiceSelection sel, intent: HotChoiceIntent.Retain))
                            {
                                result = new HotStepResult(Executed: true, NeedsChoice: true, Outcome: s.TerminalOutcome);
                                return true;
                            }
                            if (sel.Kind == HotChoiceKind.None || sel.CardUidOrIndex == 0)
                                break;
                            picked[pickedCount++] = sel.CardUidOrIndex;
                        }
                        scratch.EndChoiceGroup();
                        for (int i = 0; i < pickedCount && !scratch.NeedsChoice; i++)
                        {
                            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, picked[i]);
                            if (idx < 0)
                                continue;
                            // 原生 OnPlay 逐张 CardPileCmd.Add 到手牌，顺序是追加到牌手末尾；
                            // 插到牌手顶会把多张保留牌的相对顺序反转，导致下一回合状态指纹不匹配。
                            HotCombatEngine.MoveCardToHandOrDiscard(ref s, idx);
                            int handIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Hand, picked[i]);
                            if (handIdx >= 0)
                                s.Cards[handIdx].Flags |= HotCardFlags.SingleTurnRetain;
                        }
                    }
                }

                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                if (!scratch.NeedsChoice)
                    HotCombatEngine.RequestPlayerTurnEnd();
                break;
            }

            case HotCustomCardId.WatcherVault:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherExtraTurnPower, 1, isCardSource: true);
                HotCombatEngine.RequestPlayerTurnEnd();
                break;

            case HotCustomCardId.WatcherBlasphemy:
            {
                EnterStance(ref s, ref cold, rules, scratch, Stance.Divinity);
                if (!scratch.NeedsChoice)
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherEndTurnDeathPower, 1, isCardSource: true);
                    ushort deathDefId = rules.GetPowerDefId(HotPowerId.WatcherEndTurnDeathPower);
                    int deathIdx = HotCombatEngine.FindPowerIndex(in s, 0, deathDefId);
                    if (deathIdx >= 0)
                        s.Powers[deathIdx].Aux0 = s.PlayerTurnNumber;
                }
                break;
            }

            case HotCustomCardId.WatcherWallop:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && HotCombatEngine.t_lastAttackUnblockedDamage > 0)
                {
                    // WatcherWallop.OnPlay calls GainBlock with ValueProp.Unpowered | Move:
                    // no Dexterity, but it remains a card block (Paels' Legion / Vambrace can double it).
                    GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId,
                        HotCombatEngine.t_lastAttackUnblockedDamage, isUnpowered: true);
                }
                break;

            case HotCustomCardId.WatcherTalkToTheHand:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (!scratch.NeedsChoice && HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot))
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, (byte)(3 + targetEnemySlot), 0, HotPowerId.WatcherBlockReturnPower,
                        HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 2), isCardSource: true);
                break;

            case HotCustomCardId.WatcherWaveOfTheHand:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherWaveOfTheHandPower,
                    HotCombatEngine.GetNamedVarInt(in card, def, "MagicNumber", 1), isCardSource: true);
                break;

            case HotCustomCardId.WatcherSerenity:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherRestfulPower, 1, isCardSource: true);
                if (!scratch.NeedsChoice)
                    EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherRelinquish:
                HotCombatEngine.RequestPlayerTurnEnd();
                break;

            case HotCustomCardId.WatcherExpunger:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot,
                    def.GetDamage(card.UpgradeLevel, card.Var0Delta),
                    HotCombatEngine.GetNamedVarInt(in card, def, "Repeat", 1));
                break;

            case HotCustomCardId.WatcherStancePotionCalmChoice:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                break;

            case HotCustomCardId.WatcherStancePotionWrathChoice:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                break;

            case HotCustomCardId.WatcherEstablishment:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherEstablishmentPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherPerseverance:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                break;

            case HotCustomCardId.WatcherWindmillStrike:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherSandsOfTime:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherLessonLearned:
            {
                bool wasAlive = HotCombatEngine.IsValidEnemyTarget(in s, targetEnemySlot);
                bool shouldTriggerFatal = wasAlive
                    && HotCombatEngine.ShouldEnemyDeathTriggerFatal(in s, rules, targetEnemySlot);
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot,
                    def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                if (shouldTriggerFatal && !scratch.NeedsChoice
                    && (s.Enemies[targetEnemySlot].Vital.Flags & HotCreatureFlags.Alive) == 0)
                {
                    // Fatal upgrades one random run-deck card; only the future-combat value matters here.
                    s.Counters[(int)HotCounterSlot.WatcherLessonLearnedUpgrade]++;
                }
                break;
            }

            case HotCustomCardId.WatcherDeusExMachina:
            case HotCustomCardId.WatcherRevelation_P:
            case HotCustomCardId.WatcherHymnV2:
            case HotCustomCardId.WatcherIntentProxy:
            case HotCustomCardId.WatcherDrawTalismanRandomDeck:
            case HotCustomCardId.WatcherDrawTalismanDirectedHand:
                // Unplayable/display/choice-option cards; their effects are triggered from draw,
                // Scry, or DrawTalisman selection paths.
                break;

            case HotCustomCardId.WatcherDrawTalisman:
            {
                ushort randomId = rules.GetCardDefId(HotCustomCardId.WatcherDrawTalismanRandomDeck);
                ushort directedId = rules.GetCardDefId(HotCustomCardId.WatcherDrawTalismanDirectedHand);
                if (randomId == 0 || directedId == 0)
                    break;

                Span<ushort> modeOptions = stackalloc ushort[2];
                modeOptions[0] = randomId;
                modeOptions[1] = directedId;
                HotCombatEngine.SetPendingGeneratedChoiceOptions(modeOptions);
                if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, cardDefId, 1, 1,
                        out HotChoiceSelection modeSel, cold: cold, intent: HotChoiceIntent.Unknown))
                {
                    result = new HotStepResult(Executed: true, NeedsChoice: true, Outcome: s.TerminalOutcome);
                    return true;
                }
                if (modeSel.Kind != HotChoiceKind.GeneratedCard || (modeSel.CardDefId != randomId && modeSel.CardDefId != directedId))
                    break;
                bool directed = modeSel.CardDefId == directedId;
                int times = def.GetMagic(card.UpgradeLevel);
                if (times <= 0)
                    break;

                Span<ushort> targets = stackalloc ushort[HotLimits.MaxCards];
                int targetCount = 0;
                if (directed)
                {
                    for (int i = 0; i < s.HandCount && targetCount < targets.Length; i++)
                        targets[targetCount++] = s.Cards[i].CardUid;
                }
                else
                {
                    for (int i = 0; i < s.TotalCardCount && targetCount < targets.Length; i++)
                    {
                        if (s.Cards[i].CardUid != card.CardUid)
                            targets[targetCount++] = s.Cards[i].CardUid;
                    }
                }

                ulong runSeed = (uint)s.Counters[(int)HotCounterSlot.RunSeedLow]
                    | ((ulong)(uint)s.Counters[(int)HotCounterSlot.RunSeedHigh] << 32);
                uint roundMix = unchecked((uint)s.RoundNumber * 2654435761u);
                HotRngState rng = HotRng.CreateFromSeed(runSeed ^ roundMix);

                Span<HotEnchantmentId> filtered = stackalloc HotEnchantmentId[DrawTalismanEnchantments.Length];
                for (int t = 0; t < targetCount; t++)
                {
                    for (int rep = 0; rep < times; rep++)
                    {
                        int idx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, targets[t]);
                        if (idx < 0)
                            break;
                        ref readonly HotCard target = ref s.Cards[idx];
                        HotCardDef targetDef = rules.Cards[target.CardDefId];
                        if (directed)
                        {
                            int poolCount = 0;
                            for (int e = 0; e < DrawTalismanEnchantments.Length; e++)
                            {
                                if (CanApplyDrawTalismanEnchantment(in s, rules, cold, in target, targetDef, DrawTalismanEnchantments[e], directed: true))
                                    filtered[poolCount++] = DrawTalismanEnchantments[e];
                            }
                            if (poolCount == 0)
                                continue;
                            int pick = HotRng.NextInt(ref rng, poolCount);
                            ApplyDrawTalismanEnchantment(ref s, ref cold, rules, idx, filtered[pick]);
                        }
                        else
                        {
                            int pick = HotRng.NextInt(ref rng, DrawTalismanEnchantments.Length);
                            HotEnchantmentId ench = DrawTalismanEnchantments[pick];
                            if (!CanApplyDrawTalismanEnchantment(in s, rules, cold, in target, targetDef, ench, directed: false))
                                continue;
                            ApplyDrawTalismanEnchantment(ref s, ref cold, rules, idx, ench);
                        }
                    }
                }
                break;
            }

            case HotCustomCardId.WatcherPreach:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherDevotionPower, 2, isCardSource: true);
                if (!scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherGospelPower, 1, isCardSource: true);
                break;

            case HotCustomCardId.WatcherMasterReality:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherMasterRealityPower, 1, isCardSource: true);
                break;

            case HotCustomCardId.WatcherCollect:
            {
                int x = HotCombatEngine.ResolveCoreEnergyX(rules, card.CapturedEnergy) + (card.UpgradeLevel > 0 ? 1 : 0);
                if (x > 0)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherCollectPower, x, isCardSource: true);
                break;
            }

            case HotCustomCardId.WatcherConjureBlade:
            {
                int x = HotCombatEngine.ResolveCoreEnergyX(rules, card.CapturedEnergy) + (card.UpgradeLevel > 0 ? 1 : 0);
                ushort expungerId = rules.GetCardDefId(HotCustomCardId.WatcherExpunger);
                if (expungerId != 0)
                {
                    int idx = HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, expungerId, HotPileKind.Draw, dstOffset: -2, upgraded: false, createdByPlayer: true);
                    if (idx >= 0)
                    {
                        HotCardDef expDef = rules.Cards[s.Cards[idx].CardDefId];
                        int repeatIdx = -1;
                        for (int i = 0; i < expDef.OrderedVarNames.Length; i++)
                        {
                            if (expDef.OrderedVarNames[i] == "Repeat") { repeatIdx = i; break; }
                        }
                        if (repeatIdx >= 0 && repeatIdx < expDef.BaseVarValues.Length)
                        {
                            int baseRepeat = (int)Math.Truncate(expDef.BaseVarValues[repeatIdx]);
                            int delta = x - baseRepeat;
                            if (repeatIdx == expDef.Var0Index)
                                s.Cards[idx].Var0Delta = (short)Math.Clamp(delta, short.MinValue, short.MaxValue);
                            else if (repeatIdx == expDef.Var1Index)
                                s.Cards[idx].Var1Delta = (short)Math.Clamp(delta, short.MinValue, short.MaxValue);
                        }
                    }
                }
                break;
            }

            case HotCustomCardId.WatcherColdObservation:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherColdObservationPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherSwivel:
                GainPlayedBlock(ref s, ref cold, rules, scratch, card, cardDefId, def.GetBlock(card.UpgradeLevel, card.Var1Delta));
                if (!scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.FreeAttackPower, 1, isCardSource: true);
                break;

            case HotCustomCardId.WatcherWishAlmighty:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StrengthPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherWishLiveForever:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherWishPlatedArmorPower,
                    def.GetMagic(card.UpgradeLevel), isCardSource: true);
                break;

            case HotCustomCardId.WatcherWishFameAndFortune:
            {
                int gold = def.GetMagic(card.UpgradeLevel);
                s.Gold += gold;
                if (gold > 0)
                    s.LongTermResourceValue += gold;
                break;
            }

            case HotCustomCardId.WatcherMockery:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Wrath);
                if (card.CardPrivate == 0)
                    AddGeneratedCopyToHand(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherPersuasion);
                break;

            case HotCustomCardId.WatcherPersuasion:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Calm);
                if (card.CardPrivate == 0)
                    AddGeneratedCopyToHand(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherMockery);
                break;

            case HotCustomCardId.WatcherSanctification:
                EnterStance(ref s, ref cold, rules, scratch, Stance.Divinity);
                if (!scratch.NeedsChoice)
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherEndTurnDeathPower, 1, isCardSource: true);
                    ushort deathDefId = rules.GetPowerDefId(HotPowerId.WatcherEndTurnDeathPower);
                    int deathIdx = HotCombatEngine.FindPowerIndex(in s, 0, deathDefId);
                    if (deathIdx >= 0)
                        s.Powers[deathIdx].Aux0 = s.PlayerTurnNumber;
                }
                break;

            case HotCustomCardId.WatcherSignatureMove:
                Attack(ref s, ref cold, rules, scratch, card, cardDefId, targetEnemySlot, def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1);
                break;

            case HotCustomCardId.WatcherOmniscience:
            {
                if (s.DrawCount == 0)
                    break;
                if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.DrawPile, cardDefId, 1, 1,
                        out HotChoiceSelection sel, cold: cold, intent: HotChoiceIntent.AutoPlay))
                {
                    result = new HotStepResult(Executed: true, NeedsChoice: true, Outcome: s.TerminalOutcome);
                    return true;
                }
                if (sel.Kind != HotChoiceKind.DrawPile || sel.CardUidOrIndex == 0)
                    break;
                int chosenIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, sel.CardUidOrIndex);
                if (chosenIdx < 0)
                    break;
                ushort chosenUid = s.Cards[chosenIdx].CardUid;
                HotPiles.MoveCard(ref s, chosenIdx, HotPileKind.Play, s.PlayCount);
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherOmniscienceDoublePower, 1, isCardSource: true);
                if (scratch.NeedsChoice)
                    break;

                int playIdx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, chosenUid);
                if (playIdx >= 0)
                    HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, playIdx, targetEnemySlot: -1, forceExhaust: false);
                if (scratch.NeedsChoice)
                    break;

                ushort doubleDefId = rules.GetPowerDefId(HotPowerId.WatcherOmniscienceDoublePower);
                int doubleIdx = HotCombatEngine.FindPowerIndex(in s, 0, doubleDefId);
                if (doubleIdx >= 0)
                {
                    HotCombatEngine.RemovePowerAt(ref s, doubleIdx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }

                int finalIdx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, chosenUid);
                if (finalIdx >= 0 && HotPiles.PileOfIndex(in s, finalIdx) != HotPileKind.Exhaust)
                    HotCombatEngine.ExhaustCard(ref s, ref cold, rules, scratch, finalIdx, causedByEthereal: false);
                break;
            }

            case HotCustomCardId.WatcherForeignInfluence:
            {
                // The live pool can exceed HotLimits.MaxStackAllocElements (176 attacks in the
                // current Watcher mod). Sizing by the actual source pool avoids silently
                // truncating the candidate list before the common RNG shuffle.
                ushort[] otherPool = rules.OtherCharacterCardPool;
                Span<ushort> pool = otherPool.Length <= 512
                    ? stackalloc ushort[otherPool.Length]
                    : new ushort[otherPool.Length];
                int count = 0;
                // WatcherForeignInfluence.OnPlay builds its candidate pool from
                // owner.UnlockState.CharacterCardPools minus the owner's own pool (removed only
                // when more than one character pool exists), then keeps Attacks. The root builder
                // already encoded that exact set and ordering in OtherCharacterCardPool; do NOT
                // append the current character's CombatCharacterAttackPool (that changes the RNG
                // shuffle and makes the generated options disagree with the live game).
                for (int i = 0; i < otherPool.Length && count < pool.Length; i++)
                {
                    ushort id = rules.OtherCharacterCardPool[i];
                    if (id >= rules.Cards.Length)
                        continue;
                    HotCardDef candidate = rules.Cards[id];
                    // WatcherForeignInfluence.OnPlay: Type == Attack && Rarity != Token.
                    // The live Where excludes Token even though FilterForCombat does not.
                    if (candidate.Type == CardType.Attack && candidate.Rarity != CardRarity.Token)
                        pool[count++] = id;
                }
                if (count == 0)
                    break;

                Span<ushort> picked = stackalloc ushort[3];
                int got = HotPotions.TakeRandomDistinct(pool[..count], 3, ref s.Rng[(int)HotRngStream.CombatCardGeneration], picked);
                if (got == 0)
                    break;

                HotCombatEngine.SetPendingGeneratedChoiceOptions(picked[..got]);
                if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, cardDefId, 1, 1,
                        out HotChoiceSelection sel, cold: cold, intent: HotChoiceIntent.ToHand))
                {
                    result = new HotStepResult(Executed: true, NeedsChoice: true, Outcome: s.TerminalOutcome);
                    return true;
                }
                if (sel.Kind != HotChoiceKind.GeneratedCard || sel.CardDefId == 0)
                    break;
                int addedIdx = HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, sel.CardDefId, HotPileKind.Hand, dstOffset: -1, upgraded: false, createdByPlayer: true);
                if (addedIdx >= 0 && card.UpgradeLevel > 0)
                    HotPotions.SetCardFreeThisTurn(ref s.Cards[addedIdx], ref cold);
                break;
            }

            case HotCustomCardId.WatcherWish_P:
            {
                ushort a = rules.GetCardDefId(HotCustomCardId.WatcherWishAlmighty);
                ushort b = rules.GetCardDefId(HotCustomCardId.WatcherWishLiveForever);
                ushort c = rules.GetCardDefId(HotCustomCardId.WatcherWishFameAndFortune);
                if (a == 0 || b == 0 || c == 0)
                    break;

                Span<ushort> options = stackalloc ushort[3];
                options[0] = a;
                options[1] = b;
                options[2] = c;
                HotCombatEngine.SetPendingGeneratedChoiceOptions(options);
                if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, cardDefId, 1, 1,
                        out HotChoiceSelection sel, cold: cold, intent: HotChoiceIntent.Unknown))
                {
                    result = new HotStepResult(Executed: true, NeedsChoice: true, Outcome: s.TerminalOutcome);
                    return true;
                }
                if (sel.Kind != HotChoiceKind.GeneratedCard || sel.CardDefId == 0 || sel.CardDefId >= rules.Cards.Length)
                    break;
                HotCardDef chosenDef = rules.Cards[sel.CardDefId];
                // Option token cards carry only base MagicNumber. The real Wish card applies its
                // upgraded values by choosing these options (Strength 3/4, Plated Armor 6/8,
                // Gold 25/30), so do not read the option card's non-upgraded MagicNumber.
                int value = chosenDef.CardId switch
                {
                    HotCustomCardId.WatcherWishAlmighty => card.UpgradeLevel > 0 ? 4 : 3,
                    HotCustomCardId.WatcherWishLiveForever => card.UpgradeLevel > 0 ? 8 : 6,
                    HotCustomCardId.WatcherWishFameAndFortune => card.UpgradeLevel > 0 ? 30 : 25,
                    _ => chosenDef.GetMagic(card.UpgradeLevel),
                };
                if (chosenDef.CardId == HotCustomCardId.WatcherWishAlmighty)
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StrengthPower, value, isCardSource: true);
                }
                else if (chosenDef.CardId == HotCustomCardId.WatcherWishLiveForever)
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherWishPlatedArmorPower, value, isCardSource: true);
                }
                else if (chosenDef.CardId == HotCustomCardId.WatcherWishFameAndFortune)
                {
                    s.Gold += value;
                    if (value > 0)
                    {
                        s.LongTermResourceValue += value;
                        s.Counters[(int)HotCounterSlot.WatcherWishGold]++;
                    }
                }
                break;
            }

            default:
                throw new PredictionUnsupportedException($"Unsupported Watcher card '{def.Entry}' ({cardId}).");
        }

        result = new HotStepResult(Executed: true, NeedsChoice: scratch.NeedsChoice, Outcome: s.TerminalOutcome);
        return true;
    }

    private static void Attack(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCard card,
        ushort cardDefId,
        int targetEnemySlot,
        int baseDamage,
        int hits)
    {
        int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
        HotCombatEngine.ExecuteDealerSingleTargetAttack(
            ref s, ref cold, rules, scratch,
            dealerSlot: 0, cardIdx: playIdx, cardDefId: cardDefId,
            targetEnemySlot: targetEnemySlot, baseDamage: baseDamage, hits: hits, powered: true);
    }

    private static void GainPlayedBlock(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCard card,
        ushort cardDefId,
        int baseBlock,
        bool isUnpowered = false)
    {
        int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
        HotCombatEngine.GainBlockInternal(
            ref s, ref cold, rules, scratch,
            targetSlot: 0, baseAmount: baseBlock, isCardBlock: true,
            cardIdx: playIdx, cardDefId: cardDefId, isUnpowered: isUnpowered);
    }

    internal static Stance CurrentStance(in CombatHotState s, HotRules rules)
    {
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherDivinity) > 0)
            return Stance.Divinity;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherWrath) > 0)
            return Stance.Wrath;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherCalm) > 0)
            return Stance.Calm;
        return Stance.None;
    }

    internal static void EnterStance(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        Stance newStance)
    {
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherCannotChangeStancePower) > 0)
            return;
        Stance current = CurrentStance(in s, rules);
        if (current == newStance)
            return;

        if (current == Stance.Calm)
            HotCombatEngine.GainEnergy(ref s, rules, 2 + (rules.HasRelic(HotRelicId.WatcherVioletLotus) ? 1 : 0));

        RemoveStancePower(ref s, rules, HotPowerId.WatcherCalm);
        RemoveStancePower(ref s, rules, HotPowerId.WatcherWrath);
        RemoveStancePower(ref s, rules, HotPowerId.WatcherDivinity);

        switch (newStance)
        {
            case Stance.Calm:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherCalm, 1, isCardSource: true);
                break;
            case Stance.Wrath:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherWrath, 1, isCardSource: true);
                break;
            case Stance.Divinity:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherDivinity, 1, isCardSource: true);
                HotCombatEngine.GainEnergy(ref s, rules, 3);
                break;
        }

        if (!scratch.NeedsChoice)
        {
            int mentalFortress = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherMentalFortressPower);
            if (mentalFortress > 0)
                HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, 0, mentalFortress, isCardBlock: false);
        }
        if (!scratch.NeedsChoice && newStance == Stance.Wrath)
        {
            // Watcher 的 RushdownPower 在进入愤怒时只累加 PendingDraws；
            // 真正的抽牌发生在当前牌离开 Play 区的 AfterCardChangedPiles（见 CardPlay 末尾）。
            int rushdown = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherRushdownPower);
            if (rushdown > 0)
                s.Counters[(int)HotCounterSlot.WatcherPendingRushdownDraws] += rushdown;
        }

        // Flurry of Blows: whenever you change Stances, return it from the discard pile to your hand.
        if (!scratch.NeedsChoice)
            ReturnCardIdFromDiscardToHand(ref s, rules, HotCustomCardId.WatcherFlurryOfBlows);
    }

    private static void ReturnCardIdFromDiscardToHand(ref CombatHotState s, HotRules rules, HotCustomCardId cardId)
    {
        if (s.DiscardCount == 0)
            return;

        int max = Math.Min((int)s.DiscardCount, HotLimits.MaxChoicesPerAction);
        Span<ushort> uids = stackalloc ushort[HotLimits.MaxChoicesPerAction];
        int count = 0;
        int discardStart = HotPiles.ZoneStart(in s, HotPileKind.Discard);
        for (int i = 0; i < max; i++)
        {
            ref readonly HotCard candidate = ref s.Cards[discardStart + i];
            if (candidate.CardDefId != 0 && candidate.CardDefId < rules.Cards.Length
                && rules.Cards[candidate.CardDefId].CardId == cardId)
            {
                uids[count++] = candidate.CardUid;
            }
        }

        for (int i = 0; i < count; i++)
        {
            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, uids[i]);
            if (idx >= 0)
                HotCombatEngine.MoveCardToHandOrDiscardTop(ref s, idx);
        }
    }

    private static void RemoveStancePower(ref CombatHotState s, HotRules rules, HotPowerId powerId)
    {
        ushort defId = rules.GetPowerDefId(powerId);
        if (defId == 0)
            return;
        int idx = HotCombatEngine.FindPowerIndex(in s, 0, defId);
        if (idx < 0)
            return;
        HotCombatEngine.RemovePowerAt(ref s, idx);
        s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
    }

    internal static void GainMantra(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int amount)
    {
        if (amount <= 0)
            return;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.WatcherMantra, amount, isCardSource: true);
        s.Counters[(int)HotCounterSlot.TotalMantraGainedThisCombat] += amount;
        s.Counters[(int)HotCounterSlot.MantraGainedThisTurn] += amount;
        if (scratch.NeedsChoice)
            return;

        int mantra = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherMantra);
        if (mantra < 10)
            return;

        RemoveStancePower(ref s, rules, HotPowerId.WatcherMantra);
        EnterStance(ref s, ref cold, rules, scratch, Stance.Divinity);
    }

    internal static void OnPlayerTurnEnd(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch)
    {
        if (CurrentStance(in s, rules) == Stance.Divinity)
            RemoveStancePower(ref s, rules, HotPowerId.WatcherDivinity);
    }

    /// <summary>
    /// Scry N: inspect the top N cards of the draw pile and choose any subset to discard.
    /// Each top card is offered as an optional single-card draw-pile choice; kept cards stay on top
    /// in their original relative order. Returns false when a choice pause was requested.
    /// </summary>
    internal static bool Scry(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        ushort sourceCardDefId,
        int count)
    {
        if (count <= 0)
            return true;

        if (rules.HasRelic(HotRelicId.WatcherGoldenEye))
            count += 2;

        int n = Math.Min(Math.Min(count, s.DrawCount), HotLimits.MaxChoicesPerAction);
        Span<ushort> topUids = stackalloc ushort[HotLimits.MaxChoicesPerAction];
        int drawStart = HotPiles.ZoneStart(in s, HotPileKind.Draw);
        for (int i = 0; i < n; i++)
            topUids[i] = s.Cards[drawStart + i].CardUid;

        Span<ushort> allowed = stackalloc ushort[HotLimits.MaxChoicesPerAction];
        for (int i = 0; i < n; i++)
            allowed[i] = topUids[i];
        int allowedCount = n;
        bool groupStarted = false;
        for (int i = 0; i < n && allowedCount > 0; i++)
        {
            if (!groupStarted)
            {
                scratch.BeginChoiceGroup(
                    HotChoiceGroupFlags.Unordered | HotChoiceGroupFlags.Optional | HotChoiceGroupFlags.MultiPick);
                groupStarted = true;
            }
            if (!HotCombatEngine.RequestChoiceFiltered(
                    ref s, scratch, HotChoiceKind.DrawPile, sourceCardDefId, 0, (byte)n,
                    allowed[..allowedCount], out HotChoiceSelection sel, cold: cold,
                    intent: HotChoiceIntent.Discard))
                return false;

            if (sel.Kind == HotChoiceKind.None || sel.CardUidOrIndex == 0)
                break;

            ushort uid = sel.CardUidOrIndex;
            int selectedAt = -1;
            for (int allowedIndex = 0; allowedIndex < allowedCount; allowedIndex++)
            {
                if (allowed[allowedIndex] == uid)
                {
                    selectedAt = allowedIndex;
                    break;
                }
            }
            if (selectedAt < 0)
                continue;
            for (int allowedIndex = selectedAt; allowedIndex + 1 < allowedCount; allowedIndex++)
                allowed[allowedIndex] = allowed[allowedIndex + 1];
            allowedCount--;

            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, uid);
            if (idx >= 0)
            {
                HotCardDef discardedDef = rules.Cards[s.Cards[idx].CardDefId];
                if (discardedDef.CardId == HotCustomCardId.WatcherHymnV2
                    && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherKnowFatePower) > 0)
                    throw new PredictionUnsupportedException("Watcher HymnV2 OnScryDiscarded (Know Fate / Awaken Fate) is not implemented.");
                int revealEnergy = 0;
                if (discardedDef.CardId == HotCustomCardId.WatcherRevelation_P)
                    revealEnergy = HotCombatEngine.GetNamedVarInt(in s.Cards[idx], discardedDef, "Energy", 1);
                HotCombatEngine.DiscardCard(ref s, ref cold, rules, scratch, idx);
                if (!scratch.NeedsChoice && revealEnergy > 0)
                    HotCombatEngine.GainEnergy(ref s, rules, revealEnergy);
            }
            if (scratch.NeedsChoice)
                return false;
        }
        if (groupStarted)
            scratch.EndChoiceGroup();

        ReturnCardIdFromDiscardToHand(ref s, rules, HotCustomCardId.WatcherWeave);

        // Nirvana: whenever you Scry, gain Block.
        int nirvana = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherNirvanaPower);
        if (nirvana > 0)
            HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, 0, nirvana, isCardBlock: false);

        return true;
    }

    private static void AddCardToDraw(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId)
    {
        ushort defId = rules.GetCardDefId(cardId);
        if (defId != 0)
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, HotPileKind.Draw, dstOffset: -2, upgraded: false, createdByPlayer: true);
    }

    private static void AddCardToHand(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId)
    {
        ushort defId = rules.GetCardDefId(cardId);
        if (defId != 0)
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, HotPileKind.Hand, dstOffset: -1, upgraded: false, createdByPlayer: true);
    }

    private static bool CanApplyDrawTalismanEnchantment(
        in CombatHotState s,
        HotRules rules,
        HotColdSidecar? cold,
        in HotCard card,
        HotCardDef def,
        HotEnchantmentId enchantment,
        bool directed)
    {
        if (def.Type is not (CardType.Attack or CardType.Skill or CardType.Power))
            return false;

        byte enchDefId = rules.GetEnchantmentDefId(enchantment);
        if (enchDefId == 0 || HotEnchantmentRuntime.HasEnchantmentDefId(in card, cold, enchDefId))
            return false;

        switch (enchantment)
        {
            case HotEnchantmentId.Sharp:
            case HotEnchantmentId.Instinct:
            case HotEnchantmentId.Vigorous:
                return def.Type == CardType.Attack;

            case HotEnchantmentId.Nimble:
                return !directed || (def.Type != CardType.Attack && def.GainsBlock);

            case HotEnchantmentId.Slither:
                return !directed || !HotCombatEngine.HasEffectiveRetainKeyword(in s, in card, rules);

            case HotEnchantmentId.Spiral:
                return !directed || def.Rarity == CardRarity.Basic;

            default:
                return true;
        }
    }

    private static void ApplyDrawTalismanEnchantment(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        int cardIdx,
        HotEnchantmentId enchantment)
    {
        byte defId = rules.GetEnchantmentDefId(enchantment);
        if (defId == 0)
            throw new PredictionUnsupportedException($"DrawTalisman enchantment '{enchantment}' is not imported.");
        ref HotCard card = ref s.Cards[cardIdx];
        if (card.EnchId == 0)
        {
            card.EnchId = defId;
            card.EnchAmt = 1;
            card.EnchStatus = 0;
            card.EnchPrivate = 0;
            return;
        }
        HotColdSidecar.AddExtraEnchantment(ref cold, card.CardUid, defId, 1, 0, 0);
    }

    private static void AddGeneratedCopyToHand(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId)
    {
        int idx = AddGeneratedFixedCardToHand(ref s, ref cold, rules, scratch, cardId);
        if (idx < 0)
            return;
        s.Cards[idx].CardPrivate = 1;
        HotCombatEngine.CostSetThisCombat(ref s.Cards[idx], ref cold, 0);
    }

    private static int AddGeneratedFixedCardToHand(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId)
    {
        ushort defId = rules.GetCardDefId(cardId);
        return defId != 0
            ? HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, HotPileKind.Hand, dstOffset: -1, upgraded: false, createdByPlayer: true)
            : -1;
    }
}
