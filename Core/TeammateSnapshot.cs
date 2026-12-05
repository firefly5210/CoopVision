using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;

namespace CoopVision.Core;

public sealed class CardEntrySnapshot
{
    public int InstanceKey { get; init; }
    public string Title { get; init; } = string.Empty;
    public string CostText { get; init; } = string.Empty;
    public int StarCost { get; init; }
    public CardType Type { get; init; }
    public CardRarity Rarity { get; init; }
    public bool IsUpgraded { get; init; }
    public bool IsHoveredByTeammate { get; init; }
    public bool IsTargetedByTeammate { get; init; }
    public string ExtraBadge { get; init; } = string.Empty;
    public string TypeAndRarityLine { get; init; } = string.Empty;
    public Texture2D? PortraitTexture { get; init; }

    // Lazy hover-only providers so polling never decodes BigPortrait or formats descriptions eagerly
    public Func<Texture2D?>? BigPortraitProvider { get; init; }
    public Func<string>? DescriptionProvider { get; init; }

    private bool _bigPortraitEvaluated;
    private Texture2D? _cachedBigPortrait;
    private string? _cachedDescription;

    public Texture2D? GetBigPortraitTexture()
    {
        if (!_bigPortraitEvaluated)
        {
            _bigPortraitEvaluated = true;
            try
            {
                _cachedBigPortrait = BigPortraitProvider?.Invoke() ?? PortraitTexture;
            }
            catch
            {
                _cachedBigPortrait = PortraitTexture;
            }
        }
        return _cachedBigPortrait;
    }

    public string GetBbcodeDescription()
    {
        if (_cachedDescription == null)
        {
            try
            {
                _cachedDescription = DescriptionProvider?.Invoke() ?? string.Empty;
            }
            catch
            {
                _cachedDescription = string.Empty;
            }
        }
        return _cachedDescription;
    }
}

public sealed class ItemBadgeSnapshot
{
    public string Title { get; init; } = string.Empty;
    public string CounterText { get; init; } = string.Empty;
    public string StaticBbcodeDescription { get; init; } = string.Empty;
    public Func<string>? DescriptionProvider { get; init; }
    public bool IsDebuff { get; init; }
    public bool IsHoveredByTeammate { get; init; }
    public Color AccentColor { get; init; } = new(0.75f, 0.78f, 0.86f);
    public Texture2D? IconTexture { get; init; }

    private string? _cachedDescription;

    public string GetBbcodeDescription()
    {
        if (_cachedDescription == null)
        {
            if (DescriptionProvider != null)
            {
                try
                {
                    _cachedDescription = DescriptionProvider.Invoke() ?? string.Empty;
                }
                catch
                {
                    _cachedDescription = StaticBbcodeDescription;
                }
            }
            else
            {
                _cachedDescription = StaticBbcodeDescription;
            }
        }
        return _cachedDescription;
    }
}

public sealed class CardRewardGroupSnapshot
{
    public string Title { get; init; } = "卡牌奖励";
    public bool IsPopulated { get; init; }
    public bool IsTakenOrSkipped { get; init; }
    public List<CardEntrySnapshot> Cards { get; init; } = [];
}

public sealed class RewardSetSnapshot
{
    public int SetId { get; init; }
    public bool AllCompleted { get; init; }
    public List<CardRewardGroupSnapshot> CardRewards { get; init; } = [];
    public List<ItemBadgeSnapshot> OtherRewards { get; init; } = [];
}

public sealed class ShopSnapshot
{
    public bool IsAvailable { get; init; }
    public bool IsBlitz { get; init; }
    public string CardRemovalStatus { get; init; } = string.Empty;
    public List<CardEntrySnapshot> Cards { get; init; } = [];
    public List<ItemBadgeSnapshot> RelicsAndPotions { get; init; } = [];
}

public sealed class RoomActivitySnapshot
{
    public string RestSiteSummary { get; init; } = string.Empty;
    public List<ItemBadgeSnapshot> RestSiteOptions { get; init; } = [];
    public string EventTitle { get; init; } = string.Empty;
    public string EventVoteSummary { get; init; } = string.Empty;
    public List<ItemBadgeSnapshot> EventOptions { get; init; } = [];
    public string TreasureVoteSummary { get; init; } = string.Empty;
    public List<ItemBadgeSnapshot> TreasureRelics { get; init; } = [];
    public ShopSnapshot Shop { get; init; } = new();
}

public sealed class TeammateSnapshot
{
    public ulong NetId { get; init; }
    public int SlotIndex { get; init; }
    public bool IsLocalPlayer { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string CharacterName { get; init; } = string.Empty;
    public Color CharacterColor { get; init; } = new(0.85f, 0.75f, 0.45f);

    public int CurrentHp { get; init; }
    public int MaxHp { get; init; }
    public int Block { get; init; }
    public int Gold { get; init; }
    public string CompanionStatus { get; init; } = string.Empty;
    public bool HasCompanion { get; init; }
    public int CompanionHp { get; init; }
    public int CompanionMaxHp { get; init; }
    public int CompanionBlock { get; init; }

    public NetScreenType ScreenType { get; init; }
    public string ScreenLabel { get; init; } = string.Empty;
    public Color ScreenBadgeColor { get; init; } = new(0.45f, 0.65f, 0.90f);

    public bool IsInCombat { get; init; }
    public int TurnNumber { get; init; }
    public int Energy { get; init; }
    public int MaxEnergy { get; init; }
    public int Stars { get; init; }
    public bool IsReadyToEndTurn { get; init; }
    public bool IsTargeting { get; init; }
    public string HoveredSummary { get; init; } = string.Empty;

    public List<CardEntrySnapshot> Hand { get; init; } = [];
    public List<CardEntrySnapshot> DrawPile { get; init; } = [];
    public List<CardEntrySnapshot> DiscardPile { get; init; } = [];
    public List<CardEntrySnapshot> ExhaustPile { get; init; } = [];
    public List<ItemBadgeSnapshot> Powers { get; init; } = [];
    public List<ItemBadgeSnapshot> Orbs { get; init; } = [];

    public bool HasPendingCardRewards { get; init; }
    public List<RewardSetSnapshot> RewardSets { get; init; } = [];

    public List<ItemBadgeSnapshot> Potions { get; init; } = [];
    public RoomActivitySnapshot RoomActivity { get; init; } = new();

    public int ContentSignature { get; init; }
}
