using CoopVision.Core;
using Godot;

namespace CoopVision.UI;

public static class TeammateCardWidget
{
    public static Control CreateCardRow(CardEntrySnapshot card, FloatingTooltipLayer? tooltip, bool interactive = true)
    {
        var panel = new PanelContainer
        {
            MouseFilter = interactive ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        var normalStyle = UiThemeFactory.CreateCardRowStyle(
            card.Rarity,
            card.IsHoveredByTeammate,
            card.IsTargetedByTeammate,
            mouseInside: false);
        panel.AddThemeStyleboxOverride("panel", normalStyle);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 8);

        string costDisplay = FormatCostDisplay(card);

        // Left: Artwork thumbnail with corner-overlaid cost badge
        var artHolder = CreateArtBox(card, 56f, 40f, costDisplay, showTypeCorner: false);
        row.AddChild(artHolder);

        // Middle: Title + optional secondary badge line
        Color titleColor = card.IsUpgraded
            ? new Color(0.50f, 0.96f, 0.60f)
            : new Color(0.96f, 0.97f, 1.00f);

        var middleVBox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        middleVBox.AddThemeConstantOverride("separation", 1);

        var titleLabel = new Label
        {
            Text = card.Title,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 13);
        titleLabel.AddThemeColorOverride("font_color", titleColor);
        middleVBox.AddChild(titleLabel);

        string statusTag = card.IsTargetedByTeammate
            ? "🎯 瞄准中"
            : (card.IsHoveredByTeammate ? "👁 队友悬停" : card.ExtraBadge);

        if (!string.IsNullOrWhiteSpace(statusTag))
        {
            var extraLabel = new Label
            {
                Text = statusTag,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            extraLabel.AddThemeFontSizeOverride("font_size", 11);
            Color tagCol = ResolveTagColor(card, statusTag);
            extraLabel.AddThemeColorOverride("font_color", tagCol);
            middleVBox.AddChild(extraLabel);
        }

        row.AddChild(middleVBox);

        // Right: Type pill
        var (shortType, typeColor) = UiThemeFactory.GetCardTypeVisual(card.Type);
        var typePill = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        typePill.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateStatPillStyle(
            typeColor with { A = 0.65f },
            new Color(typeColor.R * 0.20f, typeColor.G * 0.20f, typeColor.B * 0.20f, 0.85f)));

        var typeLabel = new Label
        {
            Text = shortType,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        typeLabel.AddThemeFontSizeOverride("font_size", 11);
        typeLabel.AddThemeColorOverride("font_color", typeColor);
        typePill.AddChild(typeLabel);
        row.AddChild(typePill);

        panel.AddChild(row);

        if (interactive && tooltip != null)
        {
            var hoverStyle = UiThemeFactory.CreateCardRowStyle(
                card.Rarity,
                card.IsHoveredByTeammate,
                card.IsTargetedByTeammate,
                mouseInside: true);
            WireCardTooltip(panel, card, titleColor, costDisplay, normalStyle, hoverStyle, tooltip);
        }

        return panel;
    }

    public static Control CreateCardGridTile(CardEntrySnapshot card, FloatingTooltipLayer? tooltip, float tileWidth = 114f)
    {
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Pass,
            CustomMinimumSize = new Vector2(tileWidth, 0),
            // Fixed width (no expand) so short rows (e.g. 3-card rewards) stay compact
            SizeFlagsHorizontal = Control.SizeFlags.Fill
        };

        var normalStyle = UiThemeFactory.CreateCardGridTileStyle(
            card.Rarity,
            card.IsHoveredByTeammate,
            card.IsTargetedByTeammate,
            mouseInside: false);
        panel.AddThemeStyleboxOverride("panel", normalStyle);

        var vbox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        vbox.AddThemeConstantOverride("separation", 2);

        string costDisplay = FormatCostDisplay(card);
        float artW = Math.Max(68f, tileWidth - 12f);
        float artH = Math.Clamp(artW * 0.58f, 46f, 72f);

        var artBox = CreateArtBox(card, artW, artH, costDisplay, showTypeCorner: true);
        artBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        vbox.AddChild(artBox);

        Color titleColor = card.IsUpgraded
            ? new Color(0.50f, 0.96f, 0.60f)
            : new Color(0.96f, 0.97f, 1.00f);

        var titleLabel = new Label
        {
            Text = card.Title,
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 11);
        titleLabel.AddThemeColorOverride("font_color", titleColor);
        vbox.AddChild(titleLabel);

        string statusTag = card.IsTargetedByTeammate
            ? "🎯 瞄准"
            : (card.IsHoveredByTeammate ? "👁 悬停" : card.ExtraBadge);
        if (!string.IsNullOrWhiteSpace(statusTag))
        {
            var tagLabel = new Label
            {
                Text = statusTag,
                HorizontalAlignment = HorizontalAlignment.Center,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            tagLabel.AddThemeFontSizeOverride("font_size", 10);
            tagLabel.AddThemeColorOverride("font_color", ResolveTagColor(card, statusTag));
            vbox.AddChild(tagLabel);
        }

        panel.AddChild(vbox);

        if (tooltip != null)
        {
            var hoverStyle = UiThemeFactory.CreateCardGridTileStyle(
                card.Rarity,
                card.IsHoveredByTeammate,
                card.IsTargetedByTeammate,
                mouseInside: true);
            WireCardTooltip(panel, card, titleColor, costDisplay, normalStyle, hoverStyle, tooltip);
        }

        return panel;
    }

    public static Control CreateItemChip(ItemBadgeSnapshot badge, FloatingTooltipLayer? tooltip, bool interactive = true)
    {
        var panel = new PanelContainer
        {
            MouseFilter = interactive ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore
        };

        var normalStyle = UiThemeFactory.CreateBadgeStyle(badge.AccentColor, badge.IsHoveredByTeammate, mouseInside: false);
        panel.AddThemeStyleboxOverride("panel", normalStyle);

        var hbox = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        hbox.AddThemeConstantOverride("separation", 5);

        if (badge.IconTexture != null)
        {
            var iconRect = new TextureRect
            {
                Texture = badge.IconTexture,
                CustomMinimumSize = new Vector2(24, 24),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            hbox.AddChild(iconRect);
        }

        var label = new Label
        {
            Text = badge.Title,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AddThemeColorOverride(
            "font_color",
            badge.IsDebuff ? new Color(1.0f, 0.62f, 0.62f) : new Color(0.92f, 0.94f, 0.98f));
        hbox.AddChild(label);

        if (!string.IsNullOrWhiteSpace(badge.CounterText))
        {
            bool isPrice = badge.CounterText.EndsWith("G", StringComparison.OrdinalIgnoreCase);
            var counterLabel = new Label
            {
                Text = isPrice ? badge.CounterText : $"({badge.CounterText})",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            counterLabel.AddThemeFontSizeOverride("font_size", 12);
            counterLabel.AddThemeColorOverride(
                "font_color",
                isPrice ? new Color(1.0f, 0.86f, 0.32f) : badge.AccentColor);
            hbox.AddChild(counterLabel);
        }

        panel.AddChild(hbox);

        if (interactive && tooltip != null)
        {
            var hoverStyle = UiThemeFactory.CreateBadgeStyle(badge.AccentColor, badge.IsHoveredByTeammate, mouseInside: true);
            void ShowItemTip()
            {
                panel.AddThemeStyleboxOverride("panel", hoverStyle);
                tooltip.ShowTooltip(panel, badge.Title, badge.AccentColor, badge.CounterText, badge.GetBbcodeDescription(), badge.IconTexture, isCardArt: false);
            }
            void HideItemTip()
            {
                panel.AddThemeStyleboxOverride("panel", normalStyle);
                tooltip.HideForOwner(panel);
            }

            panel.MouseEntered += ShowItemTip;
            panel.MouseExited += HideItemTip;
            panel.GuiInput += ev =>
            {
                bool isTap = (ev is InputEventScreenTouch st && st.Pressed && st.Index == 0)
                             || (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left);
                if (!isTap) return;
                if (tooltip.IsShowingForOwner(panel))
                    HideItemTip();
                else
                    ShowItemTip();
            };
        }

        return panel;
    }

    private static Control CreateArtBox(CardEntrySnapshot card, float width, float height, string costDisplay, bool showTypeCorner)
    {
        var frame = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(width, height)
        };
        frame.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateCardArtFrameStyle(
            card.Rarity, card.IsHoveredByTeammate, card.IsTargetedByTeammate));

        var canvas = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(width - 2f, height - 2f),
            ClipContents = true
        };

        if (card.PortraitTexture != null)
        {
            var texRect = new TextureRect
            {
                Texture = card.PortraitTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorRight = 1f,
                AnchorBottom = 1f
            };
            canvas.AddChild(texRect);
        }
        else
        {
            // Graceful fallback swatch if a custom card has no portrait texture
            Color fallbackCol = UiThemeFactory.GetRarityColor(card.Rarity);
            var bgRect = new ColorRect
            {
                Color = new Color(fallbackCol.R * 0.28f, fallbackCol.G * 0.28f, fallbackCol.B * 0.28f, 0.92f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorRight = 1f,
                AnchorBottom = 1f
            };
            canvas.AddChild(bgRect);
        }

        // Top-left cost badge overlay
        var costBadge = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(2f, 2f)
        };
        costBadge.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.07f, 0.12f, 0.88f),
            BorderColor = new Color(0.95f, 0.80f, 0.36f, 0.92f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 4,
            ContentMarginRight = 4,
            ContentMarginTop = 0,
            ContentMarginBottom = 0
        });

        var costLabel = new Label
        {
            Text = costDisplay,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        costLabel.AddThemeFontSizeOverride("font_size", 11);
        costLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.92f, 0.50f));
        costBadge.AddChild(costLabel);
        canvas.AddChild(costBadge);

        if (showTypeCorner)
        {
            var (shortType, typeColor) = UiThemeFactory.GetCardTypeVisual(card.Type);
            var typeCorner = new PanelContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorLeft = 1f,
                AnchorRight = 1f,
                OffsetLeft = -22f,
                OffsetRight = -2f,
                OffsetTop = 2f
            };
            typeCorner.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.05f, 0.07f, 0.12f, 0.86f),
                BorderColor = typeColor with { A = 0.85f },
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 3,
                ContentMarginRight = 3,
                ContentMarginTop = 0,
                ContentMarginBottom = 0
            });
            var tl = new Label
            {
                Text = shortType,
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            tl.AddThemeFontSizeOverride("font_size", 10);
            tl.AddThemeColorOverride("font_color", typeColor);
            typeCorner.AddChild(tl);
            canvas.AddChild(typeCorner);
        }

        frame.AddChild(canvas);
        return frame;
    }

    private static void WireCardTooltip(
        PanelContainer panel,
        CardEntrySnapshot card,
        Color titleColor,
        string costDisplay,
        StyleBoxFlat normalStyle,
        StyleBoxFlat hoverStyle,
        FloatingTooltipLayer tooltip)
    {
        string subtitle = $"{card.TypeAndRarityLine} · 费用 {costDisplay}" +
                          (string.IsNullOrWhiteSpace(card.ExtraBadge) ? "" : $" · {card.ExtraBadge}");

        void ShowCardTip()
        {
            panel.AddThemeStyleboxOverride("panel", hoverStyle);
            tooltip.ShowTooltip(
                panel,
                card.Title,
                titleColor,
                subtitle,
                card.GetBbcodeDescription(),
                card.GetBigPortraitTexture(),
                isCardArt: true);
        }

        void HideCardTip()
        {
            panel.AddThemeStyleboxOverride("panel", normalStyle);
            tooltip.HideForOwner(panel);
        }

        panel.MouseEntered += ShowCardTip;
        panel.MouseExited += HideCardTip;
        panel.GuiInput += ev =>
        {
            bool isTap = (ev is InputEventScreenTouch st && st.Pressed && st.Index == 0)
                         || (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left);
            if (!isTap) return;
            if (tooltip.IsShowingForOwner(panel))
                HideCardTip();
            else
                ShowCardTip();
        };
    }

    private static string FormatCostDisplay(CardEntrySnapshot card)
    {
        string costDisplay = string.IsNullOrEmpty(card.CostText) ? "-" : card.CostText;
        if (card.StarCost > 0)
        {
            costDisplay += $"★{card.StarCost}";
        }
        return costDisplay;
    }

    private static Color ResolveTagColor(CardEntrySnapshot card, string tag)
    {
        if (card.IsTargetedByTeammate) return new Color(1f, 0.50f, 0.42f);
        if (card.IsHoveredByTeammate) return new Color(1f, 0.86f, 0.36f);
        if (tag.Contains("特价", StringComparison.Ordinal)) return new Color(1.0f, 0.82f, 0.28f);
        if (tag.EndsWith("G", StringComparison.OrdinalIgnoreCase)) return new Color(0.98f, 0.86f, 0.44f);
        if (tag.Contains("已售出", StringComparison.Ordinal)) return new Color(0.58f, 0.62f, 0.70f);
        return new Color(0.76f, 0.86f, 0.98f);
    }
}
