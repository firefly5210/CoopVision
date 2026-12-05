using System.Runtime.CompilerServices;
using CoopVision.Config;
using CoopVision.Util;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace CoopVision.Core;

public static class TeammateDataCollector
{
    /// <summary>
    /// Ultra-lightweight O(N) integer/reference fingerprint (~0.02ms, zero string/regex/texture work).
    /// Explicitly hashes pile types and counts as delimiters so card movement between Draw and Hand always invalidates cleanly.
    /// </summary>
    public static int ComputeFastStateFingerprint(ModConfig config)
    {
        RunState? runState = Sts2ReflectionBridge.TryGetRunState();
        if (runState == null) return 0;

        var rm = RunManager.Instance;
        if (rm == null) return 0;

        var players = runState.Players;
        if (players == null || players.Count == 0) return 0;

        bool isSingleOrFake = rm.IsSingleplayerOrFakeMultiplayer && players.Count <= 1;
        if (isSingleOrFake && !config.IncludeLocalPlayerForDebug)
        {
            return 1;
        }

        CombatState? combatState = Sts2ReflectionBridge.TryGetCombatState();
        bool inCombat = combatState != null && CombatManager.Instance?.IsInProgress == true;

        var h = new HashCode();
        h.Add(runState.TotalFloor);
        h.Add(inCombat);
        h.Add(players.Count);
        h.Add(config.IncludeLocalPlayerForDebug);

        var inputSync = rm.InputSynchronizer;

        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player == null) continue;

            bool isMe = false;
            try { isMe = LocalContext.IsMe(player); } catch { /* ignore */ }
            if (isMe && !config.IncludeLocalPlayerForDebug) continue;

            h.Add(player.NetId);
            h.Add(player.Creature?.CurrentHp ?? 0);
            h.Add(player.Creature?.MaxHp ?? 0);
            h.Add(inCombat ? (player.Creature?.Block ?? 0) : 0);
            h.Add(player.Gold);

            if (player.IsOstyAlive && player.Osty != null)
            {
                h.Add(player.Osty.CurrentHp);
                h.Add(player.Osty.Block);
            }
            else
            {
                h.Add(-1);
            }

            if (inputSync != null)
            {
                try
                {
                    h.Add((int)inputSync.GetScreenType(player.NetId));
                    h.Add(inputSync.GetIsTargeting(player.NetId));
                    var hov = inputSync.GetHoveredModelData(player.NetId);
                    h.Add((int)hov.type);
                    h.Add(hov.hoveredRelicIndex ?? -1);
                    h.Add(hov.hoveredPotionIndex ?? -1);
                    h.Add(hov.hoveredModelId?.GetHashCode() ?? 0);
                    if (hov.type == HoveredModelType.Card && hov.hoveredCombatCard.HasValue)
                    {
                        var hc = hov.hoveredCombatCard.Value.ToCardModelOrNull();
                        h.Add(hc != null ? RuntimeHelpers.GetHashCode(hc) : 0);
                    }
                }
                catch
                {
                    // Ignore
                }
            }

            var pcs = player.PlayerCombatState;
            if (inCombat && pcs != null)
            {
                h.Add(pcs.TurnNumber);
                h.Add(pcs.Energy);
                h.Add(pcs.MaxEnergy);
                h.Add(pcs.Stars);
                try { h.Add(CombatManager.Instance?.IsPlayerReadyToEndTurn(player) == true); } catch { /* ignore */ }

                HashPileFast(pcs.Hand, PileType.Hand, ref h);
                HashPileFast(pcs.DrawPile, PileType.Draw, ref h);
                HashPileFast(pcs.DiscardPile, PileType.Discard, ref h);
                HashPileFast(pcs.ExhaustPile, PileType.Exhaust, ref h);

                var powers = player.Creature?.Powers;
                h.Add(powers?.Count ?? 0);
                if (powers != null)
                {
                    for (int p = 0; p < powers.Count; p++)
                    {
                        var pw = powers[p];
                        if (pw == null || !pw.IsVisible) continue;
                        h.Add(RuntimeHelpers.GetHashCode(pw));
                        h.Add(pw.DisplayAmount);
                    }
                }

                var orbs = pcs.OrbQueue?.Orbs;
                h.Add(orbs?.Count ?? 0);
                if (orbs != null)
                {
                    for (int o = 0; o < orbs.Count; o++)
                    {
                        var orb = orbs[o];
                        if (orb == null) continue;
                        h.Add(RuntimeHelpers.GetHashCode(orb));
                        h.Add(orb.PassiveVal);
                        h.Add(orb.EvokeVal);
                    }
                }
            }

            // Potions
            var potions = player.PotionSlots;
            h.Add(potions?.Count ?? 0);
            if (potions != null)
            {
                for (int p = 0; p < potions.Count; p++)
                {
                    var pot = potions[p];
                    h.Add(pot != null ? RuntimeHelpers.GetHashCode(pot) : 0);
                }
            }

            // Rewards stack
            var rewardStack = Sts2ReflectionBridge.GetPlayerRewardStack(rm.RewardsSetSynchronizer, player);
            h.Add(rewardStack.Count);
            for (int r = 0; r < rewardStack.Count; r++)
            {
                var set = rewardStack[r];
                if (set?.Rewards == null) continue;
                h.Add(set.Id);
                h.Add(set.AllRewardsSuccessfullySelected);
                h.Add(set.Rewards.Count);
                for (int k = 0; k < set.Rewards.Count; k++)
                {
                    var rw = set.Rewards[k];
                    if (rw == null) continue;
                    h.Add(RuntimeHelpers.GetHashCode(rw));
                    h.Add(rw.SuccessfullySelected);
                    if (rw is CardReward cr)
                    {
                        h.Add(cr.IsPopulated);
                        if (cr.IsPopulated)
                        {
                            h.Add(Sts2ReflectionBridge.PeekCardRewardCardsSafe(cr).Count);
                        }
                    }
                }
            }

            // Shop
            try
            {
                MerchantInventory? inv = rm.MerchantSynchronizer?.GetInventoryFor(player);
                h.Add(inv != null ? RuntimeHelpers.GetHashCode(inv) : 0);
                if (inv != null)
                {
                    int cardEntryCount = 0;
                    foreach (var ce in inv.CardEntries)
                    {
                        cardEntryCount++;
                        if (ce == null) continue;
                        h.Add(ce.IsStocked);
                        h.Add(ce.Cost);
                    }
                    h.Add(cardEntryCount);
                    if (inv.RelicEntries != null)
                    {
                        foreach (var rEntry in inv.RelicEntries)
                            if (rEntry != null) { h.Add(rEntry.IsStocked); h.Add(rEntry.Cost); }
                    }
                    if (inv.PotionEntries != null)
                    {
                        foreach (var pEntry in inv.PotionEntries)
                            if (pEntry != null) { h.Add(pEntry.IsStocked); h.Add(pEntry.Cost); }
                    }
                    if (inv.CardRemovalEntry != null)
                    {
                        h.Add(inv.CardRemovalEntry.Used);
                        h.Add(inv.CardRemovalEntry.IsStocked);
                        h.Add(inv.CardRemovalEntry.Cost);
                    }
                }
            }
            catch { /* ignore */ }

            // Rest site
            try
            {
                var rs = rm.RestSiteSynchronizer;
                if (rs != null)
                {
                    var opts = rs.GetOptionsForPlayer(player);
                    h.Add(opts?.Count ?? 0);
                    h.Add(rs.GetHoveredOptionIndex(player.NetId) ?? -1);
                    h.Add(rs.GetChosenOptionIndex(player.NetId) ?? -1);
                }
            }
            catch { /* ignore */ }

            // Event
            try
            {
                var es = rm.EventSynchronizer;
                if (es != null && es.Events.Count > 0)
                {
                    var ev = es.GetEventForPlayer(player);
                    h.Add(ev != null ? RuntimeHelpers.GetHashCode(ev) : 0);
                    if (ev != null)
                    {
                        h.Add(ev.IsFinished);
                        if (!ev.IsFinished)
                        {
                            h.Add(es.GetPlayerVote(player) ?? uint.MaxValue);
                            h.Add(ev.CurrentOptions?.Count ?? 0);
                        }
                    }
                }
            }
            catch { /* ignore */ }

            // Treasure
            try
            {
                var ts = rm.TreasureRoomRelicSynchronizer;
                if (ts?.CurrentRelics != null && ts.CurrentRelics.Count > 0)
                {
                    var (recv, idx) = Sts2ReflectionBridge.GetTreasureVoteSafe(ts, player);
                    h.Add(ts.CurrentRelics.Count);
                    h.Add(recv);
                    h.Add(idx ?? -1);
                }
            }
            catch { /* ignore */ }
        }

        int code = h.ToHashCode();
        return code == 0 ? 2 : code;
    }

    private static void HashPileFast(CardPile? pile, PileType pileType, ref HashCode h)
    {
        // Explicit delimiter: pileType + Cards.Count prevents concatenation hash collision between adjacent piles!
        h.Add((int)pileType);
        var cards = pile?.Cards;
        int count = cards?.Count ?? 0;
        h.Add(count);
        if (cards == null) return;

        for (int i = 0; i < count; i++)
        {
            var card = cards[i];
            if (card == null) continue;
            h.Add(RuntimeHelpers.GetHashCode(card));
            h.Add(card.CurrentUpgradeLevel);
            try
            {
                var ec = card.EnergyCost;
                h.Add(ec != null ? (ec.CostsX ? -99 : ec.GetWithModifiers(CostModifiers.All)) : -1);
            }
            catch
            {
                h.Add(-2);
            }
            h.Add(card.CurrentStarCost);
            if (pileType == PileType.Hand)
            {
                h.Add(card.ShouldRetainThisTurn);
                h.Add(card.ExhaustOnNextPlay);
            }
            h.Add(card.Enchantment != null ? RuntimeHelpers.GetHashCode(card.Enchantment) : 0);
            h.Add(card.Affliction != null ? RuntimeHelpers.GetHashCode(card.Affliction) : 0);
        }
    }

    public static List<TeammateSnapshot> CollectSnapshots(ModConfig config)
    {
        var results = new List<TeammateSnapshot>();
        RunState? runState = Sts2ReflectionBridge.TryGetRunState();
        if (runState == null) return results;

        var rm = RunManager.Instance;
        if (rm == null) return results;

        var players = runState.Players;
        if (players == null || players.Count == 0) return results;

        // Only activate in multiplayer runs unless singleplayer debug preview is explicitly enabled.
        bool isSingleOrFake = rm.IsSingleplayerOrFakeMultiplayer && players.Count <= 1;
        if (isSingleOrFake && !config.IncludeLocalPlayerForDebug)
        {
            return results;
        }

        CombatState? combatState = Sts2ReflectionBridge.TryGetCombatState();
        bool inCombat = combatState != null && CombatManager.Instance?.IsInProgress == true;

        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player == null) continue;

            bool isMe = false;
            try { isMe = LocalContext.IsMe(player); } catch { /* ignore */ }

            if (isMe && !config.IncludeLocalPlayerForDebug) continue;

            try
            {
                results.Add(BuildTeammateSnapshot(rm, runState, player, i, isMe, inCombat));
            }
            catch (Exception ex)
            {
                ModLog.ErrorOnce($"CollectPlayer_{player.NetId}", "Error building teammate snapshot", ex);
            }
        }

        return results;
    }

    private static TeammateSnapshot BuildTeammateSnapshot(
        RunManager rm,
        RunState runState,
        Player player,
        int slotIndex,
        bool isLocalPlayer,
        bool inCombat)
    {
        var hash = new HashCode();
        hash.Add(player.NetId);
        hash.Add(inCombat);

        string displayName = Sts2ReflectionBridge.GetPlayerDisplayName(player, slotIndex);
        if (isLocalPlayer) displayName += " (自己)";
        string charName = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(player.Character?.Title));
        Color charColor = player.Character?.NameColor ?? new Color(0.88f, 0.78f, 0.45f);

        int hp = player.Creature?.CurrentHp ?? 0;
        int maxHp = player.Creature?.MaxHp ?? 0;
        int block = inCombat ? (player.Creature?.Block ?? 0) : 0;
        int gold = player.Gold;
        hash.Add(hp);
        hash.Add(maxHp);
        hash.Add(block);
        hash.Add(gold);

        string companionStatus = string.Empty;
        bool hasCompanion = false;
        int companionHp = 0, companionMaxHp = 0, companionBlock = 0;
        if (player.IsOstyAlive && player.Osty != null)
        {
            hasCompanion = true;
            companionHp = player.Osty.CurrentHp;
            companionMaxHp = player.Osty.MaxHp;
            companionBlock = player.Osty.Block;
            companionStatus = $"奥斯蒂 {companionHp}/{companionMaxHp}" +
                              (companionBlock > 0 ? $" (+{companionBlock}盾)" : "");
            hash.Add(companionHp);
            hash.Add(companionMaxHp);
            hash.Add(companionBlock);
        }

        // Peer live screen & hovered model
        NetScreenType screenType = NetScreenType.None;
        HoveredModelData hoveredData = default;
        bool isTargeting = false;
        CardModel? hoveredCombatCard = null;

        var inputSync = rm.InputSynchronizer;
        if (inputSync != null)
        {
            try
            {
                screenType = inputSync.GetScreenType(player.NetId);
                hoveredData = inputSync.GetHoveredModelData(player.NetId);
                isTargeting = inputSync.GetIsTargeting(player.NetId);
                if (hoveredData.type == HoveredModelType.Card && hoveredData.hoveredCombatCard.HasValue)
                {
                    hoveredCombatCard = hoveredData.hoveredCombatCard.Value.ToCardModelOrNull();
                }
            }
            catch
            {
                // Safe fallback
            }
        }

        hash.Add((int)screenType);
        hash.Add(isTargeting);
        hash.Add((int)hoveredData.type);
        hash.Add(hoveredData.hoveredModelId?.ToString() ?? string.Empty);

        // Combat state
        int turnNumber = 0;
        int energy = 0;
        int maxEnergy = player.MaxEnergy;
        int stars = 0;
        bool readyEndTurn = false;

        var hand = new List<CardEntrySnapshot>();
        var drawPile = new List<CardEntrySnapshot>();
        var discardPile = new List<CardEntrySnapshot>();
        var exhaustPile = new List<CardEntrySnapshot>();
        var powers = new List<ItemBadgeSnapshot>();
        var orbs = new List<ItemBadgeSnapshot>();

        var pcs = player.PlayerCombatState;
        if (inCombat && pcs != null)
        {
            turnNumber = pcs.TurnNumber;
            energy = pcs.Energy;
            maxEnergy = pcs.MaxEnergy;
            stars = pcs.Stars;
            try { readyEndTurn = CombatManager.Instance?.IsPlayerReadyToEndTurn(player) == true; } catch { /* ignore */ }

            hash.Add(turnNumber);
            hash.Add(energy);
            hash.Add(maxEnergy);
            hash.Add(stars);
            hash.Add(readyEndTurn);

            PopulatePile(pcs.Hand, PileType.Hand, hoveredCombatCard, hoveredData, isTargeting, hand, ref hash);
            PopulatePile(pcs.DrawPile, PileType.Draw, hoveredCombatCard, hoveredData, false, drawPile, ref hash);
            PopulatePile(pcs.DiscardPile, PileType.Discard, hoveredCombatCard, hoveredData, false, discardPile, ref hash);
            PopulatePile(pcs.ExhaustPile, PileType.Exhaust, hoveredCombatCard, hoveredData, false, exhaustPile, ref hash);

            if (player.Creature?.Powers != null)
            {
                hash.Add(player.Creature.Powers.Count);
                foreach (var power in player.Creature.Powers)
                {
                    if (power == null || !power.IsVisible) continue;
                    var capturedPower = power;
                    string pTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(power.Title));
                    bool isDebuff = power.TypeForCurrentAmount == PowerType.Debuff;
                    powers.Add(new ItemBadgeSnapshot
                    {
                        Title = pTitle,
                        CounterText = power.DisplayAmount != 0 ? power.DisplayAmount.ToString() : string.Empty,
                        DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                            capturedPower.HoverTips,
                            StsTextFormatter.SafeFormatLoc(capturedPower.SmartDescription ?? capturedPower.Description)),
                        IsDebuff = isDebuff,
                        AccentColor = isDebuff ? new Color(0.95f, 0.42f, 0.42f) : new Color(0.45f, 0.88f, 0.58f),
                        IconTexture = Sts2ReflectionBridge.GetPowerIconCached(power)
                    });
                    hash.Add(pTitle);
                    hash.Add(power.DisplayAmount);
                }
            }

            if (pcs.OrbQueue?.Orbs != null)
            {
                hash.Add(pcs.OrbQueue.Orbs.Count);
                foreach (var orb in pcs.OrbQueue.Orbs)
                {
                    if (orb == null) continue;
                    var capturedOrb = orb;
                    string oTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(orb.Title));
                    orbs.Add(new ItemBadgeSnapshot
                    {
                        Title = oTitle,
                        CounterText = $"{orb.PassiveVal}/{orb.EvokeVal}",
                        DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                            capturedOrb.HoverTips,
                            StsTextFormatter.SafeFormatLoc(capturedOrb.SmartDescription ?? capturedOrb.Description)),
                        AccentColor = new Color(0.50f, 0.82f, 0.98f)
                    });
                    hash.Add(oTitle);
                    hash.Add(orb.PassiveVal);
                    hash.Add(orb.EvokeVal);
                }
            }
        }

        // Rewards & Card Drafting
        var rewardSets = CollectRewards(rm, player, hoveredData, ref hash, out bool hasPendingCardRewards);

        // Lightweight relic title list only for hovered-relic summary (native game already displays master deck & relics)
        var relicTitles = new List<string>();
        if (player.Relics != null)
        {
            for (int rIdx = 0; rIdx < player.Relics.Count; rIdx++)
            {
                var relic = player.Relics[rIdx];
                relicTitles.Add(relic != null ? StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(relic.Title)) : string.Empty);
            }
        }

        var potions = new List<ItemBadgeSnapshot>();
        if (player.PotionSlots != null)
        {
            hash.Add(player.PotionSlots.Count);
            for (int pIdx = 0; pIdx < player.PotionSlots.Count; pIdx++)
            {
                var potion = player.PotionSlots[pIdx];
                if (potion == null) continue;
                var capturedPotion = potion;
                string ptTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(potion.Title));
                bool hovered = hoveredData.type == HoveredModelType.Potion && hoveredData.hoveredPotionIndex == pIdx;
                potions.Add(new ItemBadgeSnapshot
                {
                    Title = ptTitle,
                    DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                        capturedPotion.HoverTips,
                        StsTextFormatter.SafeFormatLoc(capturedPotion.DynamicDescription)),
                    IsHoveredByTeammate = hovered,
                    AccentColor = new Color(0.58f, 0.86f, 0.96f),
                    IconTexture = Sts2ReflectionBridge.GetPotionIconCached(potion)
                });
                hash.Add(ptTitle);
                hash.Add(hovered);
            }
        }

        // Room Activity (Shop / RestSite / Event / Treasure)
        var roomActivity = CollectRoomActivity(rm, player, hoveredData, ref hash);

        string hoveredSummary = BuildHoveredSummary(hoveredCombatCard, hoveredData, relicTitles, potions);
        hash.Add(hoveredSummary);

        var (screenLabel, badgeColor) = DescribeScreen(screenType, inCombat, readyEndTurn, hasPendingCardRewards, roomActivity);

        return new TeammateSnapshot
        {
            NetId = player.NetId,
            SlotIndex = slotIndex,
            IsLocalPlayer = isLocalPlayer,
            DisplayName = displayName,
            CharacterName = charName,
            CharacterColor = charColor,
            CurrentHp = hp,
            MaxHp = maxHp,
            Block = block,
            Gold = gold,
            CompanionStatus = companionStatus,
            HasCompanion = hasCompanion,
            CompanionHp = companionHp,
            CompanionMaxHp = companionMaxHp,
            CompanionBlock = companionBlock,
            ScreenType = screenType,
            ScreenLabel = screenLabel,
            ScreenBadgeColor = badgeColor,
            IsInCombat = inCombat,
            TurnNumber = turnNumber,
            Energy = energy,
            MaxEnergy = maxEnergy,
            Stars = stars,
            IsReadyToEndTurn = readyEndTurn,
            IsTargeting = isTargeting,
            HoveredSummary = hoveredSummary,
            Hand = hand,
            DrawPile = drawPile,
            DiscardPile = discardPile,
            ExhaustPile = exhaustPile,
            Powers = powers,
            Orbs = orbs,
            HasPendingCardRewards = hasPendingCardRewards,
            RewardSets = rewardSets,
            Potions = potions,
            RoomActivity = roomActivity,
            ContentSignature = hash.ToHashCode()
        };
    }

    private static void PopulatePile(
        CardPile? pile,
        PileType pileType,
        CardModel? hoveredCombatCard,
        HoveredModelData hoveredData,
        bool isTargeting,
        List<CardEntrySnapshot> dest,
        ref HashCode hash)
    {
        // Always include pileType and exact card count as a boundary delimiter!
        hash.Add((int)pileType);
        var cards = pile?.Cards;
        hash.Add(cards?.Count ?? 0);
        if (cards == null) return;

        foreach (var card in cards)
        {
            if (card == null) continue;
            bool isHovered = hoveredCombatCard != null
                ? ReferenceEquals(card, hoveredCombatCard)
                : (pileType != PileType.Deck && hoveredData.type == HoveredModelType.Card && hoveredData.hoveredModelId != null && card.Id == hoveredData.hoveredModelId);

            var snap = BuildCardSnapshot(card, pileType, isHovered, isHovered && isTargeting);
            dest.Add(snap);
            hash.Add(snap.InstanceKey);
            hash.Add(snap.Title);
            hash.Add(snap.CostText);
            hash.Add(snap.StarCost);
            hash.Add(snap.IsHoveredByTeammate);
            hash.Add(snap.IsTargetedByTeammate);
            hash.Add(snap.ExtraBadge);
        }
    }

    private static CardEntrySnapshot BuildCardSnapshot(
        CardModel card,
        PileType pileType,
        bool isHovered,
        bool isTargeted,
        string? customExtraBadge = null)
    {
        var capturedCard = card;
        var capturedPile = pileType;
        string title = StsTextFormatter.ToPlainText(card.Title);
        string costText = FormatCardEnergyCost(card, pileType);
        int starCost = 0;
        try
        {
            if (card.CostsEnergyOrStars(false) && card.CurrentStarCost > 0)
                starCost = card.CurrentStarCost;
        }
        catch
        {
            // Ignore
        }

        var badges = new List<string>();
        if (!string.IsNullOrWhiteSpace(customExtraBadge)) badges.Add(customExtraBadge!);
        if (card.Enchantment != null)
        {
            string ench = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(card.Enchantment.Title));
            if (!string.IsNullOrWhiteSpace(ench)) badges.Add($"附魔:{ench}");
        }
        if (card.Affliction != null)
        {
            string aff = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(card.Affliction.Title));
            if (!string.IsNullOrWhiteSpace(aff)) badges.Add($"苦难:{aff}");
        }
        if (pileType == PileType.Hand)
        {
            if (card.ShouldRetainThisTurn) badges.Add("保留");
            if (card.ExhaustOnNextPlay) badges.Add("消耗");
        }

        string typeLabel = card.Type switch
        {
            CardType.Attack => "攻击",
            CardType.Skill => "技能",
            CardType.Power => "能力",
            CardType.Status => "状态",
            CardType.Curse => "诅咒",
            CardType.Quest => "任务",
            _ => "卡牌"
        };

        string rarityLabel = card.Rarity switch
        {
            CardRarity.Basic => "基础",
            CardRarity.Common => "普通",
            CardRarity.Uncommon => "罕见",
            CardRarity.Rare => "稀有",
            CardRarity.Ancient => "远古",
            CardRarity.Event => "事件",
            CardRarity.Token => "衍生",
            CardRarity.Curse => "诅咒",
            CardRarity.Status => "状态",
            _ => ""
        };

        return new CardEntrySnapshot
        {
            InstanceKey = RuntimeHelpers.GetHashCode(card),
            Title = title,
            CostText = costText,
            StarCost = starCost,
            Type = card.Type,
            Rarity = card.Rarity,
            IsUpgraded = card.IsUpgraded,
            IsHoveredByTeammate = isHovered,
            IsTargetedByTeammate = isTargeted,
            ExtraBadge = string.Join(" · ", badges),
            TypeAndRarityLine = string.IsNullOrEmpty(rarityLabel) ? typeLabel : $"{rarityLabel} · {typeLabel}",
            // Fast cached thumbnail (never touches BigPortrait during polling!)
            PortraitTexture = Sts2ReflectionBridge.GetCardPortraitCached(card),
            // Lazy providers evaluated ONLY when user hovers this specific card
            BigPortraitProvider = () => Sts2ReflectionBridge.GetCardBigPortraitLazyCached(capturedCard),
            DescriptionProvider = () => Sts2ReflectionBridge.ExtractCardDescriptionBbcode(capturedCard, capturedPile)
        };
    }

    private static string FormatCardEnergyCost(CardModel card, PileType pileType)
    {
        try
        {
            if (card.Type is CardType.Status or CardType.Curse && !card.CostsEnergyOrStars(false))
                return "-";

            var ec = card.EnergyCost;
            if (ec == null) return "";
            if (ec.CostsX) return "X";

            int val = pileType is PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust
                ? ec.GetWithModifiers(CostModifiers.All)
                : ec.Canonical;

            return val < 0 ? "-" : val.ToString();
        }
        catch
        {
            try
            {
                return card.EnergyCost?.Canonical >= 0 ? card.EnergyCost.Canonical.ToString() : "-";
            }
            catch
            {
                return "";
            }
        }
    }

    private static List<RewardSetSnapshot> CollectRewards(
        RunManager rm,
        Player player,
        HoveredModelData hoveredData,
        ref HashCode hash,
        out bool hasPendingCardRewards)
    {
        hasPendingCardRewards = false;
        var list = new List<RewardSetSnapshot>();
        var stack = Sts2ReflectionBridge.GetPlayerRewardStack(rm.RewardsSetSynchronizer, player);
        hash.Add(stack.Count);
        if (stack.Count == 0) return list;

        foreach (var set in stack)
        {
            if (set?.Rewards == null) continue;
            bool completed = false;
            try
            {
                completed = set.AllRewardsSuccessfullySelected
                            || rm.RewardsSetSynchronizer?.IsRewardsSetCompleted(set) == true;
            }
            catch
            {
                // Ignore
            }

            var snap = new RewardSetSnapshot
            {
                SetId = set.Id,
                AllCompleted = completed
            };
            hash.Add(set.Id);
            hash.Add(completed);

            int cardGroupIndex = 0;
            foreach (var reward in set.Rewards)
            {
                if (reward == null) continue;

                if (reward is CardReward cr)
                {
                    cardGroupIndex++;
                    bool taken = cr.SuccessfullySelected;
                    var rawCards = Sts2ReflectionBridge.PeekCardRewardCardsSafe(cr);
                    var cardSnaps = new List<CardEntrySnapshot>();
                    hash.Add(rawCards.Count);
                    foreach (var c in rawCards)
                    {
                        bool isHov = hoveredData.type == HoveredModelType.Card
                                     && hoveredData.hoveredModelId != null
                                     && c.Id == hoveredData.hoveredModelId;
                        var cs = BuildCardSnapshot(c, PileType.None, isHov, false);
                        cardSnaps.Add(cs);
                        hash.Add(cs.InstanceKey);
                        hash.Add(cs.Title);
                        hash.Add(isHov);
                    }

                    if (!completed && !taken)
                    {
                        hasPendingCardRewards = true;
                    }

                    snap.CardRewards.Add(new CardRewardGroupSnapshot
                    {
                        Title = $"选牌奖励 #{cardGroupIndex}" + (taken ? " (已领取)" : (!cr.IsPopulated ? " (待队友点开)" : "")),
                        IsPopulated = cr.IsPopulated,
                        IsTakenOrSkipped = taken || completed,
                        Cards = cardSnaps
                    });
                    hash.Add(taken);
                    hash.Add(cr.IsPopulated);
                }
                else if (reward is SpecialCardReward scr)
                {
                    var (scCard, scTaken) = Sts2ReflectionBridge.PeekSpecialCardRewardSafe(scr);
                    var cardSnaps = new List<CardEntrySnapshot>();
                    if (scCard != null)
                    {
                        bool isHov = hoveredData.type == HoveredModelType.Card
                                     && hoveredData.hoveredModelId != null
                                     && scCard.Id == hoveredData.hoveredModelId;
                        cardSnaps.Add(BuildCardSnapshot(scCard, PileType.None, isHov, false, "特殊卡牌"));
                        hash.Add(scCard.Title);
                    }
                    if (!completed && !scTaken) hasPendingCardRewards = true;

                    snap.CardRewards.Add(new CardRewardGroupSnapshot
                    {
                        Title = "特殊卡牌奖励" + (scTaken ? " (已领取)" : ""),
                        IsPopulated = scCard != null || scr.IsPopulated,
                        IsTakenOrSkipped = scTaken || completed,
                        Cards = cardSnaps
                    });
                }
                else if (reward is RelicReward rr)
                {
                    var (relic, taken) = Sts2ReflectionBridge.PeekRelicRewardSafe(rr);
                    var capturedRelic = relic;
                    string rName = relic != null
                        ? StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(relic.Title))
                        : StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(rr.Description));
                    if (string.IsNullOrWhiteSpace(rName)) rName = "遗物奖励";
                    snap.OtherRewards.Add(new ItemBadgeSnapshot
                    {
                        Title = rName + (taken ? " (已拿)" : ""),
                        DescriptionProvider = capturedRelic != null
                            ? () => Sts2ReflectionBridge.ExtractHoverTipDescription(capturedRelic.HoverTips, StsTextFormatter.SafeFormatLoc(capturedRelic.DynamicDescription))
                            : null,
                        AccentColor = taken ? new Color(0.55f, 0.58f, 0.62f) : new Color(0.95f, 0.78f, 0.38f),
                        IconTexture = Sts2ReflectionBridge.GetRelicIconCached(relic)
                    });
                    hash.Add(rName);
                    hash.Add(taken);
                }
                else if (reward is PotionReward pr)
                {
                    bool taken = Sts2ReflectionBridge.IsPotionRewardTaken(pr);
                    var pot = pr.Potion ?? pr.ClaimedPotion;
                    var capturedPot = pot;
                    string pName = pot != null
                        ? StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(pot.Title))
                        : "药水奖励";
                    snap.OtherRewards.Add(new ItemBadgeSnapshot
                    {
                        Title = pName + (taken ? " (已拿)" : ""),
                        DescriptionProvider = capturedPot != null
                            ? () => Sts2ReflectionBridge.ExtractHoverTipDescription(capturedPot.HoverTips, StsTextFormatter.SafeFormatLoc(capturedPot.DynamicDescription))
                            : null,
                        AccentColor = taken ? new Color(0.55f, 0.58f, 0.62f) : new Color(0.52f, 0.86f, 0.96f),
                        IconTexture = Sts2ReflectionBridge.GetPotionIconCached(pot)
                    });
                    hash.Add(pName);
                    hash.Add(taken);
                }
                else if (reward is GoldReward gr)
                {
                    bool taken = gr.SuccessfullySelected;
                    string gTitle = $"{gr.Amount} 金币" + (taken ? " (已拿)" : "");
                    snap.OtherRewards.Add(new ItemBadgeSnapshot
                    {
                        Title = gTitle,
                        StaticBbcodeDescription = "战斗金币奖励",
                        AccentColor = taken ? new Color(0.55f, 0.58f, 0.62f) : new Color(0.96f, 0.84f, 0.32f)
                    });
                    hash.Add(gTitle);
                }
            }

            if (snap.CardRewards.Count > 0 || snap.OtherRewards.Count > 0)
            {
                list.Add(snap);
            }
        }

        return list;
    }

    private static RoomActivitySnapshot CollectRoomActivity(
        RunManager rm,
        Player player,
        HoveredModelData hoveredData,
        ref HashCode hash)
    {
        string restSummary = string.Empty;
        var restOptions = new List<ItemBadgeSnapshot>();
        string eventTitle = string.Empty;
        string eventSummary = string.Empty;
        var eventOptions = new List<ItemBadgeSnapshot>();
        string treasureSummary = string.Empty;
        var treasureRelics = new List<ItemBadgeSnapshot>();
        var shop = new ShopSnapshot();

        // 1. Merchant / Shop
        try
        {
            MerchantInventory? inv = rm.MerchantSynchronizer?.GetInventoryFor(player);
            if (inv != null)
            {
                var shopCards = new List<CardEntrySnapshot>();
                foreach (var entry in inv.CardEntries)
                {
                    if (entry?.CreationResult?.Card == null) continue;
                    var card = entry.CreationResult.Card;
                    bool isHov = hoveredData.type == HoveredModelType.Card
                                 && hoveredData.hoveredModelId != null
                                 && card.Id == hoveredData.hoveredModelId;
                    string priceTag = !entry.IsStocked
                        ? "已售出"
                        : (entry.IsOnSale ? $"特价 {entry.Cost}G" : $"{entry.Cost}G");
                    shopCards.Add(BuildCardSnapshot(card, PileType.None, isHov, false, priceTag));
                    hash.Add(card.Title);
                    hash.Add(entry.IsStocked);
                    hash.Add(entry.Cost);
                    hash.Add(isHov);
                }
                hash.Add(shopCards.Count);

                var shopItems = new List<ItemBadgeSnapshot>();
                if (inv.RelicEntries != null)
                {
                    foreach (var re in inv.RelicEntries)
                    {
                        if (re?.Model == null) continue;
                        var capturedRelic = re.Model;
                        string rName = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(re.Model.Title));
                        shopItems.Add(new ItemBadgeSnapshot
                        {
                            Title = rName,
                            CounterText = re.IsStocked ? $"{re.Cost}G" : "已购",
                            DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                                capturedRelic.HoverTips,
                                StsTextFormatter.SafeFormatLoc(capturedRelic.DynamicDescription)),
                            AccentColor = re.IsStocked ? new Color(0.95f, 0.78f, 0.40f) : new Color(0.52f, 0.55f, 0.60f),
                            IconTexture = Sts2ReflectionBridge.GetRelicIconCached(re.Model)
                        });
                        hash.Add(rName);
                        hash.Add(re.IsStocked);
                        hash.Add(re.Cost);
                    }
                }

                if (inv.PotionEntries != null)
                {
                    foreach (var pe in inv.PotionEntries)
                    {
                        if (pe?.Model == null) continue;
                        var capturedPot = pe.Model;
                        string pName = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(pe.Model.Title));
                        shopItems.Add(new ItemBadgeSnapshot
                        {
                            Title = pName,
                            CounterText = pe.IsStocked ? $"{pe.Cost}G" : "已购",
                            DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                                capturedPot.HoverTips,
                                StsTextFormatter.SafeFormatLoc(capturedPot.DynamicDescription)),
                            AccentColor = pe.IsStocked ? new Color(0.55f, 0.86f, 0.96f) : new Color(0.52f, 0.55f, 0.60f),
                            IconTexture = Sts2ReflectionBridge.GetPotionIconCached(pe.Model)
                        });
                        hash.Add(pName);
                        hash.Add(pe.IsStocked);
                        hash.Add(pe.Cost);
                    }
                }

                string removal = string.Empty;
                if (inv.CardRemovalEntry != null)
                {
                    removal = inv.CardRemovalEntry.Used || !inv.CardRemovalEntry.IsStocked
                        ? "删牌服务：已使用"
                        : $"删牌服务：{inv.CardRemovalEntry.Cost}G";
                    hash.Add(removal);
                }

                if (shopCards.Count > 0 || shopItems.Count > 0 || !string.IsNullOrEmpty(removal))
                {
                    shop = new ShopSnapshot
                    {
                        IsAvailable = true,
                        IsBlitz = inv.IsBlitzShop,
                        CardRemovalStatus = removal,
                        Cards = shopCards,
                        RelicsAndPotions = shopItems
                    };
                }
            }
        }
        catch
        {
            // Safe ignore
        }

        // 2. Rest Site / Campfire
        try
        {
            var rs = rm.RestSiteSynchronizer;
            if (rs != null)
            {
                var opts = rs.GetOptionsForPlayer(player);
                if (opts != null && opts.Count > 0)
                {
                    int? hovIdx = rs.GetHoveredOptionIndex(player.NetId);
                    int? chosenIdx = rs.GetChosenOptionIndex(player.NetId);
                    for (int idx = 0; idx < opts.Count; idx++)
                    {
                        var opt = opts[idx];
                        if (opt == null) continue;
                        var capturedOpt = opt;
                        string title = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(opt.Title));
                        bool isChosen = chosenIdx == idx;
                        bool isHov = hovIdx == idx;
                        string tag = isChosen ? "已选" : (isHov ? "悬停中" : "");
                        if (isChosen) restSummary = $"营火已选：{title}";
                        else if (isHov && string.IsNullOrEmpty(restSummary)) restSummary = $"营火悬停：{title}";

                        Texture2D? restIcon = null;
                        try { restIcon = opt.Icon; } catch { /* ignore */ }

                        restOptions.Add(new ItemBadgeSnapshot
                        {
                            Title = title,
                            CounterText = tag,
                            DescriptionProvider = () => StsTextFormatter.ToGodotBbcode(StsTextFormatter.SafeFormatLoc(capturedOpt.Description)),
                            IsHoveredByTeammate = isHov || isChosen,
                            AccentColor = isChosen ? new Color(0.50f, 0.92f, 0.62f) : new Color(0.95f, 0.72f, 0.42f),
                            IconTexture = restIcon
                        });
                        hash.Add(title);
                        hash.Add(tag);
                        hash.Add(restIcon != null);
                    }
                }
            }
        }
        catch
        {
            // Safe ignore
        }

        // 3. Event Options & Votes
        try
        {
            var es = rm.EventSynchronizer;
            if (es != null && es.Events.Count > 0)
            {
                EventModel? ev = es.GetEventForPlayer(player);
                if (ev != null && !ev.IsFinished)
                {
                    eventTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(ev.Title));
                    uint? vote = es.GetPlayerVote(player);
                    var curOpts = ev.CurrentOptions;
                    if (curOpts != null)
                    {
                        for (int idx = 0; idx < curOpts.Count; idx++)
                        {
                            var eo = curOpts[idx];
                            if (eo == null) continue;
                            var capturedEo = eo;
                            string oTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(eo.Title));
                            bool votedThis = vote.HasValue && vote.Value == (uint)idx;
                            bool chosenThis = eo.WasChosen;
                            string badge = chosenThis ? "已选" : (votedThis ? "已投票" : (eo.IsLocked ? "锁定" : ""));
                            if (chosenThis || votedThis) eventSummary = $"事件选择：{oTitle}";

                            Texture2D? eventRelicIcon = Sts2ReflectionBridge.GetRelicIconCached(eo.Relic);

                            eventOptions.Add(new ItemBadgeSnapshot
                            {
                                Title = string.IsNullOrWhiteSpace(oTitle) ? $"选项 {idx + 1}" : oTitle,
                                CounterText = badge,
                                DescriptionProvider = () => StsTextFormatter.ToGodotBbcode(StsTextFormatter.SafeFormatLoc(capturedEo.Description)),
                                IsHoveredByTeammate = votedThis || chosenThis,
                                AccentColor = (votedThis || chosenThis) ? new Color(0.52f, 0.90f, 0.64f) : new Color(0.75f, 0.78f, 0.88f),
                                IconTexture = eventRelicIcon
                            });
                            hash.Add(oTitle);
                            hash.Add(badge);
                            hash.Add(eventRelicIcon != null);
                        }
                    }
                }
            }
        }
        catch
        {
            // Safe ignore
        }

        // 4. Treasure Chest Relic Picking
        try
        {
            var ts = rm.TreasureRoomRelicSynchronizer;
            if (ts?.CurrentRelics != null && ts.CurrentRelics.Count > 0)
            {
                var (voteReceived, voteIndex) = Sts2ReflectionBridge.GetTreasureVoteSafe(ts, player);
                for (int idx = 0; idx < ts.CurrentRelics.Count; idx++)
                {
                    var rel = ts.CurrentRelics[idx];
                    if (rel == null) continue;
                    var capturedRel = rel;
                    string rTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(rel.Title));
                    bool pickedThis = voteReceived && voteIndex == idx;
                    if (pickedThis) treasureSummary = $"宝箱投票：{rTitle}";
                    treasureRelics.Add(new ItemBadgeSnapshot
                    {
                        Title = rTitle,
                        CounterText = pickedThis ? "队友投票" : "",
                        DescriptionProvider = () => Sts2ReflectionBridge.ExtractHoverTipDescription(
                            capturedRel.HoverTips,
                            StsTextFormatter.SafeFormatLoc(capturedRel.DynamicDescription)),
                        IsHoveredByTeammate = pickedThis,
                        AccentColor = pickedThis ? new Color(0.98f, 0.84f, 0.36f) : new Color(0.78f, 0.78f, 0.84f),
                        IconTexture = Sts2ReflectionBridge.GetRelicIconCached(rel)
                    });
                    hash.Add(rTitle);
                    hash.Add(pickedThis);
                }
                if (voteReceived && !voteIndex.HasValue)
                {
                    treasureSummary = "宝箱投票：跳过";
                    hash.Add(treasureSummary);
                }
            }
        }
        catch
        {
            // Safe ignore
        }

        return new RoomActivitySnapshot
        {
            RestSiteSummary = restSummary,
            RestSiteOptions = restOptions,
            EventTitle = eventTitle,
            EventVoteSummary = eventSummary,
            EventOptions = eventOptions,
            TreasureVoteSummary = treasureSummary,
            TreasureRelics = treasureRelics,
            Shop = shop
        };
    }

    private static string BuildHoveredSummary(
        CardModel? hoveredCombatCard,
        HoveredModelData hoveredData,
        List<string> relicTitles,
        List<ItemBadgeSnapshot> potions)
    {
        if (hoveredCombatCard != null)
        {
            return StsTextFormatter.ToPlainText(hoveredCombatCard.Title);
        }

        if (hoveredData.type == HoveredModelType.Relic && hoveredData.hoveredRelicIndex is int rIdx && rIdx >= 0 && rIdx < relicTitles.Count && !string.IsNullOrWhiteSpace(relicTitles[rIdx]))
        {
            return $"遗物:{relicTitles[rIdx]}";
        }

        if (hoveredData.type == HoveredModelType.Potion && hoveredData.hoveredPotionIndex is int pIdx && pIdx >= 0 && pIdx < potions.Count)
        {
            return $"药水:{potions[pIdx].Title}";
        }

        if (hoveredData.type == HoveredModelType.Card && hoveredData.hoveredModelId != null)
        {
            return $"卡牌:{hoveredData.hoveredModelId.Entry}";
        }

        return string.Empty;
    }

    private static (string Label, Color Color) DescribeScreen(
        NetScreenType screen,
        bool inCombat,
        bool readyEndTurn,
        bool hasPendingCardRewards,
        RoomActivitySnapshot room)
    {
        if (inCombat)
        {
            if (screen == NetScreenType.CardSelection)
                return ("战斗选牌中", new Color(0.98f, 0.78f, 0.32f));
            if (screen == NetScreenType.CardPile)
                return ("查看牌堆", new Color(0.58f, 0.80f, 0.96f));
            if (readyEndTurn)
                return ("已结束回合", new Color(0.48f, 0.86f, 0.56f));
            return ("战斗出牌中", new Color(0.95f, 0.55f, 0.42f));
        }

        if (screen == NetScreenType.CardSelection)
            return ("正在三选一/选牌", new Color(0.98f, 0.80f, 0.30f));
        if (screen == NetScreenType.Rewards || hasPendingCardRewards)
            return ("查看战后奖励", new Color(0.96f, 0.76f, 0.34f));
        if (screen == NetScreenType.SharedRelicPicking || room.TreasureRelics.Count > 0)
            return ("宝箱选遗物", new Color(0.92f, 0.74f, 0.38f));
        if (room.Shop.IsAvailable)
            return ("逛商店中", new Color(0.52f, 0.88f, 0.76f));
        if (room.RestSiteOptions.Count > 0)
            return ("营火休息处", new Color(0.96f, 0.62f, 0.38f));
        if (room.EventOptions.Count > 0 || !string.IsNullOrEmpty(room.EventTitle))
            return (room.EventOptions.Count > 0 ? "事件/先古抉择" : "事件/先古对话", new Color(0.76f, 0.64f, 0.96f));
        if (screen == NetScreenType.Map)
            return ("查看地图", new Color(0.62f, 0.78f, 0.92f));
        if (screen == NetScreenType.DeckView)
            return ("查看牌组", new Color(0.68f, 0.76f, 0.90f));

        return ("房间内", new Color(0.64f, 0.70f, 0.78f));
    }
}
