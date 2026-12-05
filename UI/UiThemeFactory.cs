using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace CoopVision.UI;

public static class UiThemeFactory
{
    public static StyleBoxFlat CreateMainPanelStyle(float opacity)
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.070f, 0.084f, 0.124f, opacity),
            BorderColor = new Color(0.78f, 0.64f, 0.34f, Math.Min(1f, opacity + 0.05f)),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 10,
            CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
            ShadowColor = new Color(0f, 0f, 0f, 0.48f * opacity),
            ShadowSize = 10,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8,
            ContentMarginBottom = 6
        };
    }

    public static StyleBoxFlat CreateHeaderStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.120f, 0.146f, 0.212f, 0.96f),
            BorderColor = new Color(0.84f, 0.70f, 0.38f, 0.55f),
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 8,
            ContentMarginRight = 6,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };
    }

    public static StyleBoxFlat CreateStatDashboardStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.095f, 0.115f, 0.172f, 0.92f),
            BorderColor = new Color(0.42f, 0.48f, 0.62f, 0.42f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
    }

    public static StyleBoxFlat CreateStatPillStyle(Color borderColor, Color bgColor, int borderWidth = 1)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 7,
            ContentMarginRight = 7,
            ContentMarginTop = 2,
            ContentMarginBottom = 2
        };
    }

    public static StyleBoxFlat CreateTooltipStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.068f, 0.102f, 0.97f),
            BorderColor = new Color(0.88f, 0.74f, 0.40f, 0.95f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ShadowColor = new Color(0f, 0f, 0f, 0.65f),
            ShadowSize = 10,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
    }

    public static StyleBoxFlat CreateSectionBoxStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.105f, 0.125f, 0.175f, 0.78f),
            BorderColor = new Color(0.32f, 0.38f, 0.50f, 0.45f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
    }

    public static StyleBoxFlat CreateCardArtFrameStyle(CardRarity rarity, bool isHoveredByPeer, bool isTargetedByPeer)
    {
        Color border = isTargetedByPeer
            ? new Color(1.0f, 0.42f, 0.35f, 1.0f)
            : (isHoveredByPeer
                ? new Color(1.0f, 0.85f, 0.34f, 1.0f)
                : GetRarityColor(rarity) with { A = 0.82f });

        return new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.06f, 0.09f, 0.95f),
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 1,
            ContentMarginRight = 1,
            ContentMarginTop = 1,
            ContentMarginBottom = 1
        };
    }

    public static StyleBoxFlat CreateCardRowStyle(CardRarity rarity, bool isHoveredByPeer, bool isTargetedByPeer, bool mouseInside)
    {
        Color rarityColor = GetRarityColor(rarity);
        Color bg = mouseInside
            ? new Color(0.20f, 0.24f, 0.34f, 0.95f)
            : new Color(0.125f, 0.150f, 0.215f, 0.90f);

        Color border = isTargetedByPeer
            ? new Color(1.0f, 0.42f, 0.35f, 1.0f)
            : (isHoveredByPeer
                ? new Color(1.0f, 0.84f, 0.32f, 0.98f)
                : rarityColor with { A = mouseInside ? 0.92f : 0.65f });

        int borderWidth = (isHoveredByPeer || isTargetedByPeer) ? 2 : 1;

        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 4,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 6,
            ContentMarginRight = 7,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
    }

    public static StyleBoxFlat CreateCardGridTileStyle(CardRarity rarity, bool isHoveredByPeer, bool isTargetedByPeer, bool mouseInside)
    {
        Color rarityColor = GetRarityColor(rarity);
        Color bg = mouseInside
            ? new Color(0.20f, 0.24f, 0.34f, 0.96f)
            : new Color(0.115f, 0.138f, 0.200f, 0.92f);

        Color border = isTargetedByPeer
            ? new Color(1.0f, 0.42f, 0.35f, 1.0f)
            : (isHoveredByPeer
                ? new Color(1.0f, 0.85f, 0.32f, 1.0f)
                : rarityColor with { A = mouseInside ? 0.95f : 0.72f });

        int bw = (isHoveredByPeer || isTargetedByPeer || mouseInside) ? 2 : 1;

        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = bw,
            BorderWidthTop = 3,
            BorderWidthRight = bw,
            BorderWidthBottom = bw,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 4,
            ContentMarginRight = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 5
        };
    }

    public static StyleBoxFlat CreateBadgeStyle(Color accent, bool highlighted, bool mouseInside = false)
    {
        return new StyleBoxFlat
        {
            BgColor = mouseInside
                ? new Color(0.22f, 0.26f, 0.36f, 0.95f)
                : new Color(0.14f, 0.17f, 0.24f, 0.88f),
            BorderColor = highlighted ? new Color(1f, 0.85f, 0.35f, 1f) : accent with { A = 0.72f },
            BorderWidthLeft = highlighted ? 2 : 1,
            BorderWidthTop = highlighted ? 2 : 1,
            BorderWidthRight = highlighted ? 2 : 1,
            BorderWidthBottom = highlighted ? 2 : 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 3,
            ContentMarginBottom = 3
        };
    }

    public static StyleBoxFlat CreateResizeGripStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.20f, 0.28f, 0.78f),
            BorderColor = new Color(0.84f, 0.70f, 0.38f, 0.60f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 5,
            ContentMarginRight = 5,
            ContentMarginTop = 1,
            ContentMarginBottom = 1
        };
    }

    public static Button CreateTabButton(string text, bool active, Color? accent = null)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };

        Color borderCol = accent ?? new Color(0.80f, 0.68f, 0.38f);
        var normal = new StyleBoxFlat
        {
            BgColor = active ? new Color(0.22f, 0.27f, 0.39f, 0.96f) : new Color(0.12f, 0.14f, 0.20f, 0.80f),
            BorderColor = active ? borderCol : new Color(0.30f, 0.35f, 0.46f, 0.55f),
            BorderWidthBottom = active ? 2 : 1,
            BorderWidthTop = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 3,
            ContentMarginBottom = 3
        };

        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(0.26f, 0.31f, 0.44f, 0.96f);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.AddThemeColorOverride("font_color", active ? new Color(1f, 0.95f, 0.80f) : new Color(0.78f, 0.82f, 0.90f));
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        return btn;
    }

    public static Button CreateMiniHeaderButton(string text, string tooltipText = "")
    {
        var btn = CreateTabButton(text, active: false);
        btn.TooltipText = tooltipText;
        btn.AddThemeFontSizeOverride("font_size", 12);
        return btn;
    }

    public static Color GetRarityColor(CardRarity rarity) => rarity switch
    {
        CardRarity.Basic => new Color(0.62f, 0.66f, 0.74f),
        CardRarity.Common => new Color(0.76f, 0.80f, 0.86f),
        CardRarity.Uncommon => new Color(0.35f, 0.75f, 1.00f),
        CardRarity.Rare => new Color(0.98f, 0.80f, 0.30f),
        CardRarity.Ancient => new Color(0.40f, 0.92f, 0.85f),
        CardRarity.Event => new Color(0.96f, 0.64f, 0.36f),
        CardRarity.Token => new Color(0.72f, 0.86f, 0.78f),
        CardRarity.Curse => new Color(0.74f, 0.44f, 0.96f),
        CardRarity.Status => new Color(0.68f, 0.52f, 0.64f),
        _ => new Color(0.65f, 0.70f, 0.78f)
    };

    public static (string ShortTag, Color Color) GetCardTypeVisual(CardType type) => type switch
    {
        CardType.Attack => ("攻", new Color(0.98f, 0.48f, 0.46f)),
        CardType.Skill => ("技", new Color(0.46f, 0.88f, 0.62f)),
        CardType.Power => ("能", new Color(0.48f, 0.78f, 0.98f)),
        CardType.Status => ("态", new Color(0.75f, 0.66f, 0.78f)),
        CardType.Curse => ("咒", new Color(0.80f, 0.52f, 0.98f)),
        CardType.Quest => ("任", new Color(0.96f, 0.82f, 0.42f)),
        _ => ("卡", new Color(0.75f, 0.78f, 0.84f))
    };
}
