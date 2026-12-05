using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopVision.Util;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace CoopVision.Core;

/// <summary>
/// Strictly read-only, RNG-safe reflection and API bridge over STS2 v0.114.0.
/// Never invokes Reward.Populate() or any state-mutating method.
/// </summary>
public static class Sts2ReflectionBridge
{
    private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    private static readonly FieldInfo? RewardsSyncStatesField =
        typeof(RewardsSetSynchronizer).GetField("_rewardStates", AllFlags);

    private static readonly Type? PlayerRewardStateType =
        typeof(RewardsSetSynchronizer).GetNestedType("PlayerRewardState", AllFlags);

    private static readonly FieldInfo? PlayerRewardStackField =
        PlayerRewardStateType?.GetField("rewardsStack", AllFlags);

    private static readonly Type? RewardsSetStateType =
        typeof(RewardsSetSynchronizer).GetNestedType("RewardsSetState", AllFlags);

    private static readonly FieldInfo? RewardsSetField =
        RewardsSetStateType?.GetField("set", AllFlags);

    private static readonly FieldInfo? CardRewardCardsField =
        typeof(CardReward).GetField("_cards", AllFlags);

    private static readonly FieldInfo? SpecialCardRewardCardField =
        typeof(SpecialCardReward).GetField("_card", AllFlags);

    private static readonly FieldInfo? SpecialCardRewardTakenField =
        typeof(SpecialCardReward).GetField("_wasTaken", AllFlags);

    private static readonly FieldInfo? RelicRewardRelicField =
        typeof(RelicReward).GetField("_relic", AllFlags);

    private static readonly FieldInfo? RelicRewardPredeterminedField =
        typeof(RelicReward).GetField("_predeterminedRelic", AllFlags);

    private static readonly FieldInfo? RelicRewardTakenField =
        typeof(RelicReward).GetField("_wasTaken", AllFlags);

    private static readonly FieldInfo? PotionRewardTakenField =
        typeof(PotionReward).GetField("_wasTaken", AllFlags);

    private static readonly FieldInfo? MpContainerNodesField =
        typeof(NMultiplayerPlayerStateContainer).GetField("_nodes", AllFlags);

    private static readonly FieldInfo? MpStateMouseOverField =
        typeof(NMultiplayerPlayerState).GetField("_isMouseOver", AllFlags);

    private static readonly FieldInfo? TreasureVoteIndexField =
        typeof(TreasureRoomRelicSynchronizer).GetNestedType("PlayerVote", AllFlags)?.GetField("index", AllFlags);

    private static readonly FieldInfo? TreasureVoteReceivedField =
        typeof(TreasureRoomRelicSynchronizer).GetNestedType("PlayerVote", AllFlags)?.GetField("voteReceived", AllFlags);

    private static readonly FieldInfo? NCardPortraitField =
        typeof(NCard).GetField("_portrait", AllFlags);

    private static readonly FieldInfo? NCardAncientPortraitField =
        typeof(NCard).GetField("_ancientPortrait", AllFlags);

    private static readonly PropertyInfo? CardPortraitPngPathProp =
        typeof(CardModel).GetProperty("PortraitPngPath", AllFlags);

    private static readonly FieldInfo? PauseMenuButtonContainerField =
        typeof(NPauseMenu).GetField("_buttonContainer", AllFlags);

    private static readonly FieldInfo? PauseMenuResumeButtonField =
        typeof(NPauseMenu).GetField("_resumeButton", AllFlags);

    private static readonly FieldInfo? PauseMenuSaveAndQuitButtonField =
        typeof(NPauseMenu).GetField("_saveAndQuitButton", AllFlags);

    private static readonly FieldInfo? PauseMenuButtonLabelField =
        typeof(NPauseMenuButton).GetField("_label", AllFlags);

    // Optional soft-compat with BonModConfig (zero hard reference)
    private static bool _bonModChecked;
    private static PropertyInfo? _bonIsOpenProp;
    private static PropertyInfo? _bonIsCapturingProp;

    public static List<string> VerifyBindings()
    {
        var checks = new (string Name, object? Member)[]
        {
            ("RewardsSetSynchronizer._rewardStates", RewardsSyncStatesField),
            ("RewardsSetSynchronizer+PlayerRewardState", PlayerRewardStateType),
            ("PlayerRewardState.rewardsStack", PlayerRewardStackField),
            ("RewardsSetSynchronizer+RewardsSetState", RewardsSetStateType),
            ("RewardsSetState.set", RewardsSetField),
            ("CardReward._cards", CardRewardCardsField),
            ("SpecialCardReward._card", SpecialCardRewardCardField),
            ("SpecialCardReward._wasTaken", SpecialCardRewardTakenField),
            ("RelicReward._relic", RelicRewardRelicField),
            ("RelicReward._predeterminedRelic", RelicRewardPredeterminedField),
            ("RelicReward._wasTaken", RelicRewardTakenField),
            ("PotionReward._wasTaken", PotionRewardTakenField),
            ("NMultiplayerPlayerStateContainer._nodes", MpContainerNodesField),
            ("NMultiplayerPlayerState._isMouseOver", MpStateMouseOverField),
            ("TreasureRoomRelicSynchronizer+PlayerVote.index", TreasureVoteIndexField),
            ("TreasureRoomRelicSynchronizer+PlayerVote.voteReceived", TreasureVoteReceivedField),
            ("NCard._portrait", NCardPortraitField),
            ("NCard._ancientPortrait", NCardAncientPortraitField),
            ("NPauseMenu._buttonContainer", PauseMenuButtonContainerField),
            ("NPauseMenu._resumeButton", PauseMenuResumeButtonField),
            ("NPauseMenu._saveAndQuitButton", PauseMenuSaveAndQuitButtonField),
            ("NPauseMenuButton._label", PauseMenuButtonLabelField)
        };

        var missing = new List<string>();
        foreach (var (name, member) in checks)
        {
            if (member == null) missing.Add(name);
        }
        return missing;
    }

    public static RunState? TryGetRunState()
    {
        try
        {
            var rm = RunManager.Instance;
            if (rm == null || !rm.IsInProgress || rm.IsCleaningUp) return null;
            return rm.DebugOnlyGetState();
        }
        catch
        {
            return null;
        }
    }

    public static CombatState? TryGetCombatState()
    {
        try
        {
            var cm = CombatManager.Instance;
            if (cm == null || !cm.IsInProgress) return null;
            return cm.DebugOnlyGetState();
        }
        catch
        {
            return null;
        }
    }

    public static string GetPlayerDisplayName(Player player, int slotIndex)
    {
        try
        {
            string raw = PlatformUtil.GetPlayerName(PlatformUtil.PrimaryPlatform, player.NetId);
            if (!string.IsNullOrWhiteSpace(raw)) return raw;
        }
        catch
        {
            // Fallback below
        }

        string charTitle = StsTextFormatter.ToPlainText(StsTextFormatter.SafeFormatLoc(player.Character?.Title));
        return string.IsNullOrWhiteSpace(charTitle) ? $"玩家 {slotIndex + 1}" : $"{charTitle} #{slotIndex + 1}";
    }

    public static IReadOnlyList<RewardsSet> GetPlayerRewardStack(RewardsSetSynchronizer? sync, Player player)
    {
        var result = new List<RewardsSet>();
        if (sync == null || RewardsSyncStatesField == null || PlayerRewardStackField == null || RewardsSetField == null)
            return result;

        try
        {
            if (RewardsSyncStatesField.GetValue(sync) is not IList states) return result;
            foreach (object? state in states)
            {
                if (state == null) continue;
                if (PlayerRewardStackField.GetValue(state) is not IList stack) continue;
                foreach (object? setState in stack)
                {
                    if (setState == null) continue;
                    if (RewardsSetField.GetValue(setState) is RewardsSet set && ReferenceEquals(set.Player, player))
                    {
                        result.Add(set);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("GetPlayerRewardStack", "Failed reading reward stack", ex);
        }

        return result;
    }

    public static IReadOnlyList<CardModel> PeekCardRewardCardsSafe(CardReward cardReward)
    {
        var list = new List<CardModel>();
        try
        {
            // Never call Populate()! Only inspect _cards directly if already populated.
            if (!cardReward.IsPopulated) return list;
            if (CardRewardCardsField?.GetValue(cardReward) is IEnumerable rawResults)
            {
                foreach (object? item in rawResults)
                {
                    if (item is CardCreationResult ccr && ccr.Card != null)
                    {
                        list.Add(ccr.Card);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("PeekCardRewardCards", "Failed peeking CardReward._cards", ex);
        }
        return list;
    }

    public static (CardModel? Card, bool WasTaken) PeekSpecialCardRewardSafe(SpecialCardReward special)
    {
        try
        {
            var card = SpecialCardRewardCardField?.GetValue(special) as CardModel;
            bool taken = SpecialCardRewardTakenField?.GetValue(special) as bool? ?? special.SuccessfullySelected;
            return (card, taken);
        }
        catch
        {
            return (null, special.SuccessfullySelected);
        }
    }

    public static (RelicModel? Relic, bool WasTaken) PeekRelicRewardSafe(RelicReward relicReward)
    {
        try
        {
            var relic = relicReward.ClaimedRelic
                        ?? RelicRewardRelicField?.GetValue(relicReward) as RelicModel
                        ?? RelicRewardPredeterminedField?.GetValue(relicReward) as RelicModel;
            bool taken = RelicRewardTakenField?.GetValue(relicReward) as bool? ?? relicReward.SuccessfullySelected;
            return (relic, taken);
        }
        catch
        {
            return (null, relicReward.SuccessfullySelected);
        }
    }

    public static bool IsPotionRewardTaken(PotionReward potionReward)
    {
        try
        {
            return PotionRewardTakenField?.GetValue(potionReward) as bool? ?? potionReward.SuccessfullySelected;
        }
        catch
        {
            return potionReward.SuccessfullySelected;
        }
    }

    public static (bool VoteReceived, int? Index) GetTreasureVoteSafe(TreasureRoomRelicSynchronizer sync, Player player)
    {
        try
        {
            object vote = sync.GetPlayerVote(player);
            bool received = TreasureVoteReceivedField?.GetValue(vote) as bool? ?? false;
            int? index = TreasureVoteIndexField?.GetValue(vote) as int?;
            return (received, index);
        }
        catch
        {
            return (false, null);
        }
    }

    public static IReadOnlyList<NMultiplayerPlayerState> GetLeftBarPlayerNodes(NMultiplayerPlayerStateContainer? container)
    {
        if (container == null || MpContainerNodesField == null) return [];
        try
        {
            if (MpContainerNodesField.GetValue(container) is IReadOnlyList<NMultiplayerPlayerState> typed)
                return typed;
        }
        catch
        {
            // Ignore
        }
        return [];
    }

    public static bool IsMpStateHovered(NMultiplayerPlayerState stateNode)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(stateNode) || !stateNode.IsVisibleInTree()) return false;
            if (MpStateMouseOverField?.GetValue(stateNode) is bool over && over) return true;
            var hitbox = stateNode.Hitbox;
            if (hitbox != null && GodotObject.IsInstanceValid(hitbox) && hitbox.IsVisibleInTree())
            {
                Vector2 mousePos = hitbox.GetGlobalMousePosition();
                return hitbox.GetGlobalRect().HasPoint(mousePos);
            }
        }
        catch
        {
            // Ignore
        }
        return false;
    }

    public static bool ShouldBlockHotkeyInput(Viewport? viewport)
    {
        try
        {
            if (NDevConsole.IsConsoleVisible) return true;
        }
        catch
        {
            // Ignore if console not initialized
        }

        if (viewport != null)
        {
            try
            {
                Control? focused = viewport.GuiGetFocusOwner();
                if (focused is LineEdit or TextEdit) return true;
            }
            catch
            {
                // Ignore
            }
        }

        if (IsBonModConfigModalActive()) return true;
        return false;
    }

    private static bool IsBonModConfigModalActive()
    {
        try
        {
            if (!_bonModChecked)
            {
                _bonModChecked = true;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name == "BonModConfig")
                    {
                        var screenType = asm.GetType("BonModConfig.NConfigScreen");
                        _bonIsOpenProp = screenType?.GetProperty("IsOpen", AllFlags);
                        _bonIsCapturingProp = screenType?.GetProperty("IsCapturing", AllFlags);
                        break;
                    }
                }
            }

            if (_bonIsCapturingProp?.GetValue(null) is true) return true;
            if (_bonIsOpenProp?.GetValue(null) is true) return true;
        }
        catch
        {
            // Ignore
        }
        return false;
    }

    public static string ExtractCardDescriptionBbcode(CardModel card, PileType pileType)
    {
        try
        {
            string desc = card.GetDescriptionForPile(pileType, null);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                return StsTextFormatter.ToGodotBbcode(desc);
            }
        }
        catch
        {
            // Fallback to static LocString
        }

        return StsTextFormatter.ToGodotBbcode(StsTextFormatter.SafeFormatLoc(card.Description));
    }

    public static string ExtractHoverTipDescription(IEnumerable<IHoverTip>? tips, string fallback)
    {
        if (tips != null)
        {
            try
            {
                foreach (var tip in tips)
                {
                    if (tip is HoverTip ht && !string.IsNullOrWhiteSpace(ht.Description))
                    {
                        return StsTextFormatter.ToGodotBbcode(ht.Description);
                    }
                }
            }
            catch
            {
                // Fallback below
            }
        }
        return StsTextFormatter.ToGodotBbcode(fallback);
    }

    private sealed class CachedTextureBox
    {
        public Texture2D? Texture;
    }

    // Weak-keyed caches: resolved at most once per model instance, auto-collected by GC when combat/run ends.
    // Prevents repeated ResourceLoader / CznCore uncached BigPortrait disk decodes & GPU uploads.
    private static readonly ConditionalWeakTable<CardModel, CachedTextureBox> CardThumbCache = new();
    private static readonly ConditionalWeakTable<CardModel, CachedTextureBox> CardBigPortraitCache = new();
    private static readonly ConditionalWeakTable<RelicModel, CachedTextureBox> RelicIconCache = new();
    private static readonly ConditionalWeakTable<PotionModel, CachedTextureBox> PotionIconCache = new();
    private static readonly ConditionalWeakTable<PowerModel, CachedTextureBox> PowerIconCache = new();

    /// <summary>
    /// Fast, cached card thumbnail resolver (safe for polling / list rendering).
    /// Compatible with CznCore BundledSkinCardArtService, BaseLib custom cards, .pck overrides, and NCard-level skin patches.
    /// Never calls CardModel.BigPortrait (which triggers uncached disk image decode in CznCore).
    /// </summary>
    public static Texture2D? GetCardPortraitCached(CardModel? card)
    {
        if (card == null) return null;

        if (CardThumbCache.TryGetValue(card, out CachedTextureBox? box))
        {
            if (box.Texture == null || GodotObject.IsInstanceValid(box.Texture))
                return box.Texture;
        }

        Texture2D? resolved = ResolveCardThumbnailOnce(card);
        CardThumbCache.AddOrUpdate(card, new CachedTextureBox { Texture = resolved });
        return resolved;
    }

    /// <summary>
    /// Lazy big portrait resolver — MUST ONLY be called on mouse hover (tooltip), NEVER during polling.
    /// Cached per CardModel instance so hovering the same card repeatedly never re-decodes disk PNGs.
    /// </summary>
    public static Texture2D? GetCardBigPortraitLazyCached(CardModel? card)
    {
        if (card == null) return null;

        if (CardBigPortraitCache.TryGetValue(card, out CachedTextureBox? box))
        {
            if (box.Texture == null || GodotObject.IsInstanceValid(box.Texture))
                return box.Texture;
        }

        Texture2D? resolved = null;
        try
        {
            resolved = card.BigPortrait;
        }
        catch
        {
            // Fallback below
        }

        resolved ??= GetCardPortraitCached(card);
        CardBigPortraitCache.AddOrUpdate(card, new CachedTextureBox { Texture = resolved });
        return resolved;
    }

    private static Texture2D? ResolveCardThumbnailOnce(CardModel card)
    {
        // Tier 1: Standard CardModel.Portrait (hits CznCore cached _textures, BaseLib, Harmony getter mods, and .pck overrides)
        Texture2D? modelPortrait = null;
        try
        {
            modelPortrait = card.Portrait;
        }
        catch
        {
            // Safe fallback
        }

        // Tier 2: Check active on-table NCard once per card instance (supports third-party mods that only patch NCard.UpdatePortrait)
        try
        {
            NCard? liveCard = NCard.FindOnTable(card, null);
            if (liveCard != null && GodotObject.IsInstanceValid(liveCard))
            {
                if (NCardAncientPortraitField?.GetValue(liveCard) is TextureRect ancientRect
                    && GodotObject.IsInstanceValid(ancientRect)
                    && ancientRect.Visible
                    && ancientRect.Texture != null)
                {
                    return ancientRect.Texture;
                }
                if (NCardPortraitField?.GetValue(liveCard) is TextureRect portraitRect
                    && GodotObject.IsInstanceValid(portraitRect)
                    && portraitRect.Texture != null)
                {
                    return portraitRect.Texture;
                }
            }
        }
        catch
        {
            // Ignore
        }

        if (modelPortrait != null) return modelPortrait;

        // Tier 3: Direct ResourceLoader fallback
        try
        {
            string? path = card.PortraitPath;
            if (!string.IsNullOrWhiteSpace(path) && ResourceLoader.Exists(path))
            {
                return ResourceLoader.Load<Texture2D>(path);
            }
            string? pngPath = CardPortraitPngPathProp?.GetValue(card) as string;
            if (!string.IsNullOrWhiteSpace(pngPath) && ResourceLoader.Exists(pngPath))
            {
                return ResourceLoader.Load<Texture2D>(pngPath);
            }
        }
        catch
        {
            // Gracefully return null
        }

        return null;
    }

    public static Texture2D? GetRelicIconCached(RelicModel? relic)
    {
        if (relic == null) return null;
        if (RelicIconCache.TryGetValue(relic, out CachedTextureBox? box)
            && (box.Texture == null || GodotObject.IsInstanceValid(box.Texture)))
            return box.Texture;

        Texture2D? tex = null;
        try { tex = relic.Icon ?? relic.BigIcon; } catch { /* ignore */ }
        RelicIconCache.AddOrUpdate(relic, new CachedTextureBox { Texture = tex });
        return tex;
    }

    public static Texture2D? GetPotionIconCached(PotionModel? potion)
    {
        if (potion == null) return null;
        if (PotionIconCache.TryGetValue(potion, out CachedTextureBox? box)
            && (box.Texture == null || GodotObject.IsInstanceValid(box.Texture)))
            return box.Texture;

        Texture2D? tex = null;
        try { tex = potion.Image ?? potion.LargeImage; } catch { /* ignore */ }
        PotionIconCache.AddOrUpdate(potion, new CachedTextureBox { Texture = tex });
        return tex;
    }

    public static Texture2D? GetPowerIconCached(PowerModel? power)
    {
        if (power == null) return null;
        if (PowerIconCache.TryGetValue(power, out CachedTextureBox? box)
            && (box.Texture == null || GodotObject.IsInstanceValid(box.Texture)))
            return box.Texture;

        Texture2D? tex = null;
        try { tex = power.Icon ?? power.BigIcon; } catch { /* ignore */ }
        PowerIconCache.AddOrUpdate(power, new CachedTextureBox { Texture = tex });
        return tex;
    }

    public static Control? GetPauseMenuButtonContainer(NPauseMenu menu) =>
        PauseMenuButtonContainerField?.GetValue(menu) as Control;

    public static NPauseMenuButton? GetPauseMenuResumeButton(NPauseMenu menu) =>
        PauseMenuResumeButtonField?.GetValue(menu) as NPauseMenuButton;

    public static NPauseMenuButton? GetPauseMenuSaveAndQuitButton(NPauseMenu menu) =>
        PauseMenuSaveAndQuitButtonField?.GetValue(menu) as NPauseMenuButton;

    public static MegaLabel? GetPauseMenuButtonLabel(NPauseMenuButton button)
    {
        if (PauseMenuButtonLabelField?.GetValue(button) is MegaLabel label)
            return label;
        return button.GetNodeOrNull<MegaLabel>("Label");
    }
}
