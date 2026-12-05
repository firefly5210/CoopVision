using Godot;

namespace CoopVision.UI;

/// <summary>
/// Non-interactive floating card/item detail tooltip with optional large card portrait or item icon preview.
/// Uses composition over a native Godot PanelContainer.
/// </summary>
public sealed class FloatingTooltipLayer
{
    public PanelContainer RootPanel { get; }

    private readonly PanelContainer _cardArtFrame;
    private readonly TextureRect _cardArtRect;
    private readonly TextureRect _itemIconRect;
    private readonly Label _titleLabel;
    private readonly Label _subtitleLabel;
    private readonly RichTextLabel _bodyLabel;
    private Control? _anchorOwner;

    public FloatingTooltipLayer()
    {
        RootPanel = new PanelContainer
        {
            Name = "CoopVisionFloatingTooltip",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 50,
            CustomMinimumSize = new Vector2(276, 0)
        };
        RootPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateTooltipStyle());

        var vbox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(256, 0)
        };
        vbox.AddThemeConstantOverride("separation", 6);

        // Large card artwork preview banner (shown for cards)
        _cardArtFrame = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(252, 168)
        };
        _cardArtFrame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.05f, 0.08f, 0.95f),
            BorderColor = new Color(0.84f, 0.70f, 0.36f, 0.75f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 2,
            ContentMarginRight = 2,
            ContentMarginTop = 2,
            ContentMarginBottom = 2
        });

        _cardArtRect = new TextureRect
        {
            CustomMinimumSize = new Vector2(248, 164),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cardArtFrame.AddChild(_cardArtRect);
        vbox.AddChild(_cardArtFrame);

        // Title row (with optional 26x26 icon for relics/potions/powers)
        var titleRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleRow.AddThemeConstantOverride("separation", 6);

        _itemIconRect = new TextureRect
        {
            Visible = false,
            CustomMinimumSize = new Vector2(32, 32),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleRow.AddChild(_itemIconRect);

        _titleLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 15);
        titleRow.AddChild(_titleLabel);

        _subtitleLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _subtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _subtitleLabel.AddThemeColorOverride("font_color", new Color(0.74f, 0.80f, 0.90f));

        var sep = new ColorRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.80f, 0.68f, 0.38f, 0.35f)
        };

        _bodyLabel = new RichTextLabel
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(256, 0)
        };
        _bodyLabel.AddThemeFontSizeOverride("normal_font_size", 13);
        _bodyLabel.AddThemeFontSizeOverride("bold_font_size", 13);
        _bodyLabel.AddThemeColorOverride("default_color", new Color(0.92f, 0.94f, 0.98f));

        vbox.AddChild(titleRow);
        vbox.AddChild(_subtitleLabel);
        vbox.AddChild(sep);
        vbox.AddChild(_bodyLabel);
        RootPanel.AddChild(vbox);
    }

    public void ShowTooltip(
        Control anchor,
        string title,
        Color titleColor,
        string subtitle,
        string bbcodeBody,
        Texture2D? previewTexture = null,
        bool isCardArt = false)
    {
        if (!GodotObject.IsInstanceValid(RootPanel)) return;

        _anchorOwner = anchor;

        bool showBigArt = isCardArt && previewTexture != null;
        _cardArtFrame.Visible = showBigArt;
        _cardArtRect.Texture = showBigArt ? previewTexture : null;

        bool showSmallIcon = !isCardArt && previewTexture != null;
        _itemIconRect.Visible = showSmallIcon;
        _itemIconRect.Texture = showSmallIcon ? previewTexture : null;

        _titleLabel.Text = title;
        _titleLabel.AddThemeColorOverride("font_color", titleColor);

        _subtitleLabel.Visible = !string.IsNullOrWhiteSpace(subtitle);
        _subtitleLabel.Text = subtitle;

        _bodyLabel.Visible = true;
        _bodyLabel.Text = string.IsNullOrWhiteSpace(bbcodeBody)
            ? "[color=#9AA4B8]（无额外说明）[/color]"
            : bbcodeBody;

        RootPanel.ResetSize();
        RootPanel.Visible = true;
        UpdatePositionNearAnchor();
    }

    public bool IsShowingForOwner(Control owner) =>
        _anchorOwner == owner && GodotObject.IsInstanceValid(RootPanel) && RootPanel.Visible;

    public void HideForOwner(Control owner)
    {
        if (_anchorOwner == owner)
        {
            HideTooltip();
        }
    }

    public void HideTooltip()
    {
        _anchorOwner = null;
        if (GodotObject.IsInstanceValid(RootPanel))
        {
            RootPanel.Visible = false;
        }
    }

    public void UpdateTracking()
    {
        if (!GodotObject.IsInstanceValid(RootPanel) || !RootPanel.Visible) return;
        if (_anchorOwner == null || !GodotObject.IsInstanceValid(_anchorOwner) || !_anchorOwner.IsVisibleInTree())
        {
            HideTooltip();
            return;
        }
        UpdatePositionNearAnchor();
    }

    private void UpdatePositionNearAnchor()
    {
        if (_anchorOwner == null || !GodotObject.IsInstanceValid(_anchorOwner)) return;
        Viewport? vp = RootPanel.GetViewport();
        if (vp == null) return;

        Vector2 vpSize = vp.GetVisibleRect().Size;
        Rect2 anchorRect = _anchorOwner.GetGlobalRect();
        Vector2 tipSize = RootPanel.Size;
        if (tipSize.X < 276) tipSize.X = 280;
        if (tipSize.Y < 60) tipSize.Y = _cardArtFrame.Visible ? 280 : 96;

        float x;
        float y;
        bool anchorInUpperHalf = anchorRect.GetCenter().Y < vpSize.Y * 0.5f;
        if (anchorInUpperHalf && anchorRect.End.Y + 8f + tipSize.Y <= vpSize.Y - 10f)
        {
            // Top strip layout: show the big preview directly BELOW the hovered tile so it never covers neighbours
            x = anchorRect.Position.X + anchorRect.Size.X * 0.5f - tipSize.X * 0.5f;
            y = anchorRect.End.Y + 8f;
        }
        else
        {
            // Legacy: prefer the left side of the anchor, otherwise the right side
            x = anchorRect.Position.X - tipSize.X - 12f;
            if (x < 12f)
            {
                x = anchorRect.End.X + 12f;
            }
            y = Math.Clamp(anchorRect.Position.Y, 10f, Math.Max(10f, vpSize.Y - tipSize.Y - 10f));
        }
        x = Math.Clamp(x, 10f, Math.Max(10f, vpSize.X - tipSize.X - 10f));
        y = Math.Clamp(y, 10f, Math.Max(10f, vpSize.Y - tipSize.Y - 10f));
        RootPanel.GlobalPosition = new Vector2(x, y);
    }
}
