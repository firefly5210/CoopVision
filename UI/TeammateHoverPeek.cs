using CoopVision.Config;
using CoopVision.Core;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace CoopVision.UI;

/// <summary>
/// Mode 2: Non-blocking quick-peek popup when hovering over a teammate's portrait/bar on the left NMultiplayerPlayerStateContainer.
/// Uses composition over a native Godot PanelContainer.
/// </summary>
public sealed class TeammateHoverPeek
{
    public PanelContainer RootPanel { get; }

    private readonly VBoxContainer _contentBox;
    private ulong _currentNetId;
    private int _lastSignature;

    public TeammateHoverPeek()
    {
        RootPanel = new PanelContainer
        {
            Name = "CoopVisionHoverPeek",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 40,
            CustomMinimumSize = new Vector2(320, 0)
        };
        RootPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateMainPanelStyle(0.95f));

        _contentBox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(300, 0)
        };
        _contentBox.AddThemeConstantOverride("separation", 6);
        RootPanel.AddChild(_contentBox);
    }

    public void UpdateHoverState(ModConfig config, IReadOnlyList<TeammateSnapshot> snapshots)
    {
        if (!GodotObject.IsInstanceValid(RootPanel)) return;

        if (!config.EnableHoverPeek || snapshots.Count == 0 || Sts2ReflectionBridge.ShouldBlockHotkeyInput(null))
        {
            HidePeek();
            return;
        }

        var container = NRun.Instance?.GlobalUi?.MultiplayerPlayerContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsVisibleInTree())
        {
            HidePeek();
            return;
        }

        NMultiplayerPlayerState? hoveredNode = null;
        TeammateSnapshot? matchedSnapshot = null;

        var nodes = Sts2ReflectionBridge.GetLeftBarPlayerNodes(container);
        foreach (var node in nodes)
        {
            if (node?.Player == null) continue;
            if (!Sts2ReflectionBridge.IsMpStateHovered(node)) continue;

            ulong pid = node.Player.NetId;
            matchedSnapshot = snapshots.FirstOrDefault(s => s.NetId == pid);
            if (matchedSnapshot != null)
            {
                hoveredNode = node;
                break;
            }
        }

        if (hoveredNode == null || matchedSnapshot == null)
        {
            HidePeek();
            return;
        }

        if (_currentNetId != matchedSnapshot.NetId || _lastSignature != matchedSnapshot.ContentSignature)
        {
            _currentNetId = matchedSnapshot.NetId;
            _lastSignature = matchedSnapshot.ContentSignature;
            RebuildContent(matchedSnapshot);
            RootPanel.ResetSize();
        }

        RootPanel.Visible = true;
        PositionNextToNode(hoveredNode);
    }

    private void HidePeek()
    {
        if (GodotObject.IsInstanceValid(RootPanel) && RootPanel.Visible)
        {
            RootPanel.Visible = false;
            _currentNetId = 0;
            _lastSignature = 0;
        }
    }

    private void PositionNextToNode(NMultiplayerPlayerState node)
    {
        Viewport? vp = RootPanel.GetViewport();
        if (vp == null) return;

        Vector2 vpSize = vp.GetVisibleRect().Size;
        Rect2 rect = node.Hitbox != null && GodotObject.IsInstanceValid(node.Hitbox)
            ? node.Hitbox.GetGlobalRect()
            : node.GetGlobalRect();

        float x = rect.End.X + 14f;
        float y = Math.Clamp(rect.Position.Y, 12f, Math.Max(12f, vpSize.Y - Math.Max(RootPanel.Size.Y, 180f) - 12f));
        RootPanel.GlobalPosition = new Vector2(x, y);
    }

    private void RebuildContent(TeammateSnapshot snap)
    {
        foreach (Node child in _contentBox.GetChildren())
        {
            _contentBox.RemoveChild(child);
            child.QueueFree();
        }

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 6);

        var header = new Label
        {
            Text = $"{snap.DisplayName} · {snap.CharacterName}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        header.AddThemeFontSizeOverride("font_size", 14);
        header.AddThemeColorOverride("font_color", snap.CharacterColor.Lerp(Colors.White, 0.35f));
        headerRow.AddChild(header);

        headerRow.AddChild(CreateMiniPill(snap.ScreenLabel, snap.ScreenBadgeColor));
        _contentBox.AddChild(headerRow);

        var statsRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        statsRow.AddThemeConstantOverride("h_separation", 5);
        statsRow.AddThemeConstantOverride("v_separation", 4);

        // HP / Energy / Block are already shown natively; keep only Gold + teammate's Osty HP (not shown natively)
        statsRow.AddChild(CreateMiniPill($"💰 {snap.Gold}G", new Color(1.0f, 0.84f, 0.28f)));
        if (snap.HasCompanion)
        {
            statsRow.AddChild(CreateMiniPill(
                $"奥斯蒂 {snap.CompanionHp}/{snap.CompanionMaxHp}" + (snap.CompanionBlock > 0 ? $" +{snap.CompanionBlock}盾" : ""),
                new Color(0.74f, 0.60f, 1.0f)));
        }
        _contentBox.AddChild(statsRow);

        if (snap.Potions.Count > 0)
        {
            var potFlow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            potFlow.AddThemeConstantOverride("h_separation", 4);
            potFlow.AddThemeConstantOverride("v_separation", 4);
            foreach (var p in snap.Potions)
            {
                potFlow.AddChild(TeammateCardWidget.CreateItemChip(p, tooltip: null, interactive: false));
            }
            _contentBox.AddChild(potFlow);
        }

        var sep = new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.80f, 0.68f, 0.38f, 0.35f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _contentBox.AddChild(sep);

        // Priority 1: In Combat -> Show live Hand + pile counts
        if (snap.IsInCombat)
        {
            var pileSummary = new Label
            {
                Text = $"手牌 {snap.Hand.Count}  |  抽牌 {snap.DrawPile.Count}  |  弃牌 {snap.DiscardPile.Count}  |  消耗 {snap.ExhaustPile.Count}",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            pileSummary.AddThemeFontSizeOverride("font_size", 12);
            pileSummary.AddThemeColorOverride("font_color", new Color(0.95f, 0.84f, 0.48f));
            _contentBox.AddChild(pileSummary);

            if (snap.Hand.Count == 0)
            {
                AddHintLabel("（当前手牌为空）");
            }
            else
            {
                foreach (var card in snap.Hand)
                {
                    _contentBox.AddChild(TeammateCardWidget.CreateCardRow(card, tooltip: null, interactive: false));
                }
            }
            return;
        }

        // Priority 2: Active Card Rewards -> Show live 3-pick options
        if (snap.RewardSets.Count > 0)
        {
            foreach (var rs in snap.RewardSets)
            {
                foreach (var cr in rs.CardRewards)
                {
                    var groupTitle = new Label
                    {
                        Text = cr.Title,
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    groupTitle.AddThemeFontSizeOverride("font_size", 12);
                    groupTitle.AddThemeColorOverride("font_color", new Color(0.98f, 0.82f, 0.38f));
                    _contentBox.AddChild(groupTitle);

                    if (!cr.IsPopulated)
                    {
                        AddHintLabel("  （队友尚未点击展开该卡牌奖励）");
                    }
                    else
                    {
                        foreach (var c in cr.Cards)
                        {
                            _contentBox.AddChild(TeammateCardWidget.CreateCardRow(c, tooltip: null, interactive: false));
                        }
                    }
                }
            }
            return;
        }

        // Priority 3: Shop / RestSite / Event / Treasure summary
        if (snap.RoomActivity.Shop.IsAvailable)
        {
            AddHintLabel($"商店在售卡牌 ({snap.RoomActivity.Shop.Cards.Count}) · {snap.RoomActivity.Shop.CardRemovalStatus}");
            foreach (var sc in snap.RoomActivity.Shop.Cards.Take(5))
            {
                _contentBox.AddChild(TeammateCardWidget.CreateCardRow(sc, tooltip: null, interactive: false));
            }
            return;
        }

        if (!string.IsNullOrWhiteSpace(snap.RoomActivity.RestSiteSummary))
        {
            AddHintLabel(snap.RoomActivity.RestSiteSummary);
        }
        if (!string.IsNullOrWhiteSpace(snap.RoomActivity.EventVoteSummary))
        {
            AddHintLabel(snap.RoomActivity.EventVoteSummary);
        }
        if (!string.IsNullOrWhiteSpace(snap.RoomActivity.TreasureVoteSummary))
        {
            AddHintLabel(snap.RoomActivity.TreasureVoteSummary);
        }

        AddHintLabel("按 F10 展开完整可缩放面板");
    }

    private static Control CreateMiniPill(string text, Color accent)
    {
        var pill = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        pill.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateStatPillStyle(
            accent with { A = 0.78f },
            new Color(accent.R * 0.22f, accent.G * 0.22f, accent.B * 0.22f, 0.88f)));

        var lbl = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", 11);
        lbl.AddThemeColorOverride("font_color", accent.Lerp(Colors.White, 0.30f));
        pill.AddChild(lbl);
        return pill;
    }

    private void AddHintLabel(string text)
    {
        var lbl = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", new Color(0.72f, 0.78f, 0.88f));
        _contentBox.AddChild(lbl);
    }
}
