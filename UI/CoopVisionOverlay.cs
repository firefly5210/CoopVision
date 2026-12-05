using System.Diagnostics;
using CoopVision.Config;
using CoopVision.Core;
using CoopVision.Util;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Runs;

namespace CoopVision.UI;

/// <summary>
/// Root overlay controller managing Mode 1 (F10 resident draggable/resizable/collapsible panel)
/// and Mode 2 (left teammate bar hover quick-peek).
/// Built via composition over native Godot nodes + native SceneTree/Window signals (0 Harmony, 0 Godot.SourceGenerators).
/// </summary>
public sealed class CoopVisionOverlay
{
    private enum MainTab
    {
        Combat = 0,
        Rewards = 1,
        Room = 2
    }

    private enum CombatPileFilter
    {
        Hand = 0,
        Draw = 1,
        Discard = 2,
        Exhaust = 3
    }

    private enum AutoSceneCategory
    {
        None = 0,
        Combat = 1,
        Rewards = 2,
        Room = 3
    }

    [Flags]
    private enum ResizeEdges
    {
        None = 0,
        Left = 1,
        Right = 2,
        Bottom = 4,
        BottomRight = Right | Bottom
    }

    public CanvasLayer RootLayer { get; }

    private readonly ModConfig _config;
    private readonly Control _panelWrapper;
    private readonly PanelContainer _mainPanel;
    private readonly PanelContainer _headerPanel;
    private readonly VBoxContainer _bodyRoot;
    private readonly Label _headerTitleLabel;
    private readonly Button _hoverToggleBtn;
    private readonly Button _opacityBtn;
    private readonly Button _collapseBtn;
    private readonly HBoxContainer _playerTabsRow;
    private readonly HBoxContainer _mainTabsRow;
    private readonly HBoxContainer _headerInfoRow;
    private readonly HBoxContainer _subRow;
    private readonly HBoxContainer _pileRow;
    private readonly ScrollContainer _scrollArea;
    private readonly VBoxContainer _tabContentBox;

    private const float MinTileWidth = 96f;
    private const float GridGap = 6f;
    private const string PauseMenuToggleButtonName = "CoopVisionToggleButton";
    private readonly HashSet<ulong> _hookedPauseMenus = [];
    private NPauseMenu? _activePauseMenu;
    private readonly Control _leftResizeStrip;
    private readonly Control _rightResizeStrip;
    private readonly Control _bottomResizeStrip;
    private readonly Control _cornerResizeHitbox;
    private readonly TeammateHoverPeek _hoverPeek;
    private readonly FloatingTooltipLayer _tooltip;
    private readonly PanelContainer _toastPanel;
    private readonly Label _toastLabel;

    private SceneTree? _attachedTree;
    private Window? _attachedRoot;
    private bool _hooksAttached;
    private bool _firstFrameLogged;
    private bool _windowInputKeySeen;

    // Fallback rising-edge key tracking (only used if Window.WindowInput never delivers key events)
    private bool _prevShiftF10Down;
    private bool _prevToggleHotkeyDown;

    private List<TeammateSnapshot> _snapshots = [];
    private ulong _selectedPlayerNetId;
    private MainTab _activeTab = MainTab.Combat;
    private CombatPileFilter _pileFilter = CombatPileFilter.Hand;
    private AutoSceneCategory _lastAutoScene = AutoSceneCategory.None;
    private string _lastAutoSceneToken = string.Empty;
    private int _renderedFullSignature;
    private int _renderedTabBodySignature;
    private int _lastFastFingerprint;
    private bool _hasFastFingerprint;
    private int _lastGridColumns;

    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private double _lastFrameSec;
    private double _pollAccumulator;
    private double _toastRemainingSec;

    // Drag-to-move state
    private bool _isDragging;
    private Vector2 _dragOffset;

    // Drag-to-resize state
    private ResizeEdges _activeResize = ResizeEdges.None;
    private Vector2 _resizeStartMouse;
    private Vector2 _resizeStartSize;
    private Vector2 _resizeStartPos;

    public CoopVisionOverlay(ModConfig config)
    {
        _config = config;

        RootLayer = new CanvasLayer
        {
            Name = "CoopVisionCanvasLayer",
            // Layer 92: above room/reward screens, below NDevConsole and modal config overlays (100+).
            Layer = 92,
            ProcessMode = Node.ProcessModeEnum.Always
        };

        _hoverPeek = new TeammateHoverPeek();
        _tooltip = new FloatingTooltipLayer();

        // Outer wrapper holds _mainPanel plus edge/corner resize strips cleanly
        _panelWrapper = new Control
        {
            Name = "CoopVisionPanelWrapper",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        _mainPanel = new PanelContainer
        {
            Name = "CoopVisionMainPanel",
            MouseFilter = Control.MouseFilterEnum.Stop,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        _mainPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateMainPanelStyle(_config.PanelOpacity));

        var outerVBox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        outerVBox.AddThemeConstantOverride("separation", 4);

        // Row 1 (drag bar): title · player tabs · main tabs · screen/gold/Osty/hover info · control buttons
        _headerPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Move,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = $"拖动移动 · 双击标题栏恢复居中 · {_config.ToggleHotkey} 显隐"
        };
        _headerPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateHeaderStyle());
        _headerPanel.GuiInput += OnHeaderGuiInput;

        var headerHBox = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        headerHBox.AddThemeConstantOverride("separation", 6);

        _headerTitleLabel = new Label
        {
            Text = "队友透视",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _headerTitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _headerTitleLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.88f, 0.58f));
        headerHBox.AddChild(_headerTitleLabel);

        _playerTabsRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _playerTabsRow.AddThemeConstantOverride("separation", 3);
        headerHBox.AddChild(_playerTabsRow);
        headerHBox.AddChild(CreateHeaderDivider());

        _mainTabsRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _mainTabsRow.AddThemeConstantOverride("separation", 3);
        headerHBox.AddChild(_mainTabsRow);
        headerHBox.AddChild(CreateHeaderDivider());

        _headerInfoRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipContents = true
        };
        _headerInfoRow.AddThemeConstantOverride("separation", 5);
        headerHBox.AddChild(_headerInfoRow);

        _hoverToggleBtn = UiThemeFactory.CreateMiniHeaderButton(
            _config.EnableHoverPeek ? "悬停:开" : "悬停:关",
            "开启/关闭左侧队友栏鼠标悬停速览");
        _hoverToggleBtn.Pressed += () =>
        {
            _config.EnableHoverPeek = !_config.EnableHoverPeek;
            _hoverToggleBtn.Text = _config.EnableHoverPeek ? "悬停:开" : "悬停:关";
            _config.Save();
        };
        headerHBox.AddChild(_hoverToggleBtn);

        _opacityBtn = UiThemeFactory.CreateMiniHeaderButton("透", "切换面板背景透明度");
        _opacityBtn.Pressed += CycleOpacity;
        headerHBox.AddChild(_opacityBtn);

        _collapseBtn = UiThemeFactory.CreateMiniHeaderButton(_config.PanelCollapsed ? "展开" : "收起", "折叠/展开卡牌区域");
        _collapseBtn.Pressed += () => SetCollapsed(!_config.PanelCollapsed, save: true, refresh: true);
        headerHBox.AddChild(_collapseBtn);

        var hideBtn = UiThemeFactory.CreateMiniHeaderButton("×", $"隐藏面板（按 {_config.ToggleHotkey} 重新呼出）");
        hideBtn.Pressed += () =>
        {
            _config.PanelVisible = false;
            _tooltip.HideTooltip();
            _config.Save();
            SyncVisibility();
        };
        headerHBox.AddChild(hideBtn);

        _headerPanel.AddChild(headerHBox);
        outerVBox.AddChild(_headerPanel);

        // Collapsible body: Row 2 (combat pile filter) + Row 3 (card strip)
        _bodyRoot = new VBoxContainer
        {
            Visible = !_config.PanelCollapsed,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _bodyRoot.AddThemeConstantOverride("separation", 4);

        _subRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false
        };
        _subRow.AddThemeConstantOverride("separation", 4);
        _pileRow = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _pileRow.AddThemeConstantOverride("separation", 3);
        _subRow.AddChild(_pileRow);
        _bodyRoot.AddChild(_subRow);

        _scrollArea = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 40f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = Control.MouseFilterEnum.Pass
        };

        _tabContentBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _tabContentBox.AddThemeConstantOverride("separation", 4);
        _scrollArea.AddChild(_tabContentBox);
        _bodyRoot.AddChild(_scrollArea);

        outerVBox.AddChild(_bodyRoot);
        _mainPanel.AddChild(outerVBox);
        _panelWrapper.AddChild(_mainPanel);

        // Invisible edge & corner resize hitboxes layered on _panelWrapper borders
        _leftResizeStrip = new Control
        {
            Name = "CoopVisionLeftResize",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Hsize,
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = -5f,
            OffsetRight = 5f,
            OffsetTop = 34f,
            OffsetBottom = -10f,
            Visible = !_config.PanelCollapsed
        };
        _leftResizeStrip.GuiInput += ev => OnResizeHandleGuiInput(_leftResizeStrip, ev, ResizeEdges.Left);
        _panelWrapper.AddChild(_leftResizeStrip);

        _rightResizeStrip = new Control
        {
            Name = "CoopVisionRightResize",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Hsize,
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = -5f,
            OffsetRight = 5f,
            OffsetTop = 34f,
            OffsetBottom = -16f,
            Visible = !_config.PanelCollapsed
        };
        _rightResizeStrip.GuiInput += ev => OnResizeHandleGuiInput(_rightResizeStrip, ev, ResizeEdges.Right);
        _panelWrapper.AddChild(_rightResizeStrip);

        _bottomResizeStrip = new Control
        {
            Name = "CoopVisionBottomResize",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Vsize,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 8f,
            OffsetRight = -22f,
            OffsetTop = -5f,
            OffsetBottom = 5f,
            Visible = !_config.PanelCollapsed
        };
        _bottomResizeStrip.GuiInput += ev => OnResizeHandleGuiInput(_bottomResizeStrip, ev, ResizeEdges.Bottom);
        _panelWrapper.AddChild(_bottomResizeStrip);

        _cornerResizeHitbox = new Control
        {
            Name = "CoopVisionCornerResize",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Fdiagsize,
            TooltipText = "按住拖拽调整宽高",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -18f,
            OffsetRight = 4f,
            OffsetTop = -18f,
            OffsetBottom = 4f,
            Visible = !_config.PanelCollapsed
        };
        var gripLabel = new Label
        {
            Text = "⤢",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetRight = -4f,
            OffsetBottom = -4f
        };
        gripLabel.AddThemeFontSizeOverride("font_size", 11);
        gripLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.82f, 0.48f, 0.85f));
        _cornerResizeHitbox.AddChild(gripLabel);
        _cornerResizeHitbox.GuiInput += ev => OnResizeHandleGuiInput(_cornerResizeHitbox, ev, ResizeEdges.BottomRight);
        _panelWrapper.AddChild(_cornerResizeHitbox);

        // Lightweight non-blocking toast for Shift+F10 / hotkey feedback
        _toastPanel = new PanelContainer
        {
            Name = "CoopVisionToast",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 60
        };
        _toastPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateTooltipStyle());

        _toastLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _toastLabel.AddThemeFontSizeOverride("font_size", 14);
        _toastLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.90f, 0.56f));
        _toastPanel.AddChild(_toastLabel);

        RootLayer.AddChild(_panelWrapper);
        RootLayer.AddChild(_hoverPeek.RootPanel);
        RootLayer.AddChild(_tooltip.RootPanel);
        RootLayer.AddChild(_toastPanel);
        _lastGridColumns = CalculateGridColumns();
    }

    public void AttachRuntimeHooks(SceneTree tree)
    {
        if (_hooksAttached) return;
        _attachedTree = tree;
        _attachedRoot = tree.Root;
        _hooksAttached = true;

        tree.ProcessFrame += OnProcessFrame;
        tree.NodeAdded += OnSceneTreeNodeAdded;
        if (_attachedRoot != null && GodotObject.IsInstanceValid(_attachedRoot))
        {
            _attachedRoot.WindowInput += OnWindowInput;
            _attachedRoot.SizeChanged += OnViewportSizeChanged;
            ScanExistingPauseMenus(_attachedRoot);
        }
        RootLayer.TreeExiting += DetachRuntimeHooks;

        ApplyPanelSize();
        ApplySavedOrDefaultPosition();
        _lastFrameSec = _frameClock.Elapsed.TotalSeconds;
        RefreshNow(forceRebuild: true);
    }

    private void DetachRuntimeHooks()
    {
        if (!_hooksAttached) return;
        _hooksAttached = false;

        try
        {
            if (_attachedTree != null && GodotObject.IsInstanceValid(_attachedTree))
            {
                _attachedTree.ProcessFrame -= OnProcessFrame;
                _attachedTree.NodeAdded -= OnSceneTreeNodeAdded;
            }
            if (_attachedRoot != null && GodotObject.IsInstanceValid(_attachedRoot))
            {
                _attachedRoot.WindowInput -= OnWindowInput;
                _attachedRoot.SizeChanged -= OnViewportSizeChanged;
            }
        }
        catch
        {
            // Ignore during engine teardown
        }
    }

    private void OnViewportSizeChanged()
    {
        if (!GodotObject.IsInstanceValid(_panelWrapper)) return;
        ApplyPanelSize();
        if (_config.PanelX < 0)
        {
            ApplySavedOrDefaultPosition();
        }
        else
        {
            ClampPanelToViewport();
        }
    }

    private void OnWindowInput(InputEvent @event)
    {
        try
        {
            if (@event is not InputEventKey keyEvent)
                return;

            if (!_windowInputKeySeen)
            {
                _windowInputKeySeen = true;
                ModLog.Info("WindowInput key hook verified active.");
            }

            if (!keyEvent.Pressed || keyEvent.Echo)
                return;

            Viewport? vp = RootLayer.GetViewport();
            if (Sts2ReflectionBridge.ShouldBlockHotkeyInput(vp))
                return;

            bool isShiftF10 = (keyEvent.Keycode == Key.F10 || keyEvent.PhysicalKeycode == Key.F10)
                              && keyEvent.ShiftPressed
                              && !keyEvent.CtrlPressed
                              && !keyEvent.AltPressed;

            if (isShiftF10)
            {
                HandleShiftF10Toggle();
                vp?.SetInputAsHandled();
                return;
            }

            if (_config.MatchesHotkey(keyEvent))
            {
                if (HandleMainPanelToggle())
                {
                    vp?.SetInputAsHandled();
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("OnWindowInput", "Error handling WindowInput", ex);
        }
    }

    private void OnProcessFrame()
    {
        try
        {
            if (!GodotObject.IsInstanceValid(RootLayer))
            {
                DetachRuntimeHooks();
                return;
            }

            if (!_firstFrameLogged)
            {
                _firstFrameLogged = true;
                ModLog.Info("SceneTree.ProcessFrame loop verified active.");
            }

            double now = _frameClock.Elapsed.TotalSeconds;
            double delta = Math.Clamp(now - _lastFrameSec, 0.0, 0.5);
            _lastFrameSec = now;

            if (!_windowInputKeySeen)
            {
                PollFallbackHotkeys();
            }

            UpdateToast(delta);

            _pollAccumulator += delta;
            if (_pollAccumulator >= 0.10)
            {
                _pollAccumulator = 0;
                if (_config.PanelVisible || _config.EnableHoverPeek)
                {
                    int fp = TeammateDataCollector.ComputeFastStateFingerprint(_config);
                    if (!_hasFastFingerprint || fp != _lastFastFingerprint)
                    {
                        _lastFastFingerprint = fp;
                        _hasFastFingerprint = true;
                        RefreshNow(forceRebuild: false);
                    }
                }
            }

            _hoverPeek.UpdateHoverState(_config, _snapshots);
            _tooltip.UpdateTracking();
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("OnProcessFrame", "Error in CoopVision ProcessFrame loop", ex);
        }
    }

    private void PollFallbackHotkeys()
    {
        Viewport? vp = RootLayer.GetViewport();
        if (Sts2ReflectionBridge.ShouldBlockHotkeyInput(vp))
        {
            _prevShiftF10Down = false;
            _prevToggleHotkeyDown = false;
            return;
        }

        bool shiftDown = Input.IsKeyPressed(Key.Shift) || Input.IsPhysicalKeyPressed(Key.Shift);
        bool ctrlDown = Input.IsKeyPressed(Key.Ctrl) || Input.IsPhysicalKeyPressed(Key.Ctrl);
        bool altDown = Input.IsKeyPressed(Key.Alt) || Input.IsPhysicalKeyPressed(Key.Alt);
        bool f10Down = Input.IsKeyPressed(Key.F10) || Input.IsPhysicalKeyPressed(Key.F10);

        bool shiftF10Down = f10Down && shiftDown && !ctrlDown && !altDown;
        if (shiftF10Down && !_prevShiftF10Down)
        {
            ModLog.Info("Fallback ProcessFrame hotkey captured Shift+F10.");
            HandleShiftF10Toggle();
        }
        _prevShiftF10Down = shiftF10Down;

        var (targetKey, needCtrl, needShift, needAlt) = _config.GetParsedHotkey();
        bool targetKeyDown = Input.IsKeyPressed(targetKey) || Input.IsPhysicalKeyPressed(targetKey);
        bool toggleDown = targetKeyDown
                          && ctrlDown == needCtrl
                          && shiftDown == needShift
                          && altDown == needAlt;
        if (toggleDown && !_prevToggleHotkeyDown)
        {
            HandleMainPanelToggle();
        }
        _prevToggleHotkeyDown = toggleDown;
    }

    private void HandleShiftF10Toggle()
    {
        _config.IncludeLocalPlayerForDebug = !_config.IncludeLocalPlayerForDebug;
        if (_config.IncludeLocalPlayerForDebug)
        {
            _config.PanelVisible = true;
            SetCollapsed(false, save: false, refresh: false);
        }
        _config.Save();
        RefreshNow(forceRebuild: true);

        bool inRun = Sts2ReflectionBridge.TryGetRunState() != null;
        ModLog.Info($"Shift+F10 toggled IncludeLocalPlayerForDebug={_config.IncludeLocalPlayerForDebug} (InRun={inRun}, Snapshots={_snapshots.Count})");

        if (_config.IncludeLocalPlayerForDebug)
        {
            ShowToast(inRun
                ? "CoopVision 单人调试预览：已开启（按 F10 显隐 / Shift+F10 关闭）"
                : "CoopVision 单人调试预览：已开启（进入对局后自动显示面板）");
        }
        else
        {
            ShowToast("CoopVision 单人调试预览：已关闭（仅联机自动启用）");
        }
    }

    private bool HandleMainPanelToggle()
    {
        if (!IsSessionEligibleForPanel())
            return false;

        _config.PanelVisible = !_config.PanelVisible;
        if (!_config.PanelVisible)
        {
            _tooltip.HideTooltip();
        }
        _config.Save();
        SyncVisibility();
        if (_config.PanelVisible)
        {
            RefreshNow(forceRebuild: true);
        }
        ModLog.Info($"Hotkey {_config.ToggleHotkey} toggled PanelVisible={_config.PanelVisible}");
        return true;
    }

    private void ShowToast(string message)
    {
        if (!GodotObject.IsInstanceValid(_toastPanel)) return;
        _toastLabel.Text = message;
        _toastPanel.ResetSize();
        _toastPanel.Visible = true;
        _toastPanel.Modulate = Colors.White;
        _toastRemainingSec = 2.8;
        PositionToast();
    }

    private void UpdateToast(double delta)
    {
        if (_toastRemainingSec <= 0 || !GodotObject.IsInstanceValid(_toastPanel)) return;
        _toastRemainingSec -= delta;
        if (_toastRemainingSec <= 0)
        {
            _toastPanel.Visible = false;
            return;
        }
        PositionToast();
        if (_toastRemainingSec < 0.6)
        {
            float alpha = (float)Math.Clamp(_toastRemainingSec / 0.6, 0.0, 1.0);
            _toastPanel.Modulate = new Color(1f, 1f, 1f, alpha);
        }
    }

    private void PositionToast()
    {
        Viewport? vp = RootLayer.GetViewport();
        if (vp == null) return;
        Vector2 vpSize = vp.GetVisibleRect().Size;
        float w = Math.Max(_toastPanel.Size.X, 340f);
        _toastPanel.GlobalPosition = new Vector2((vpSize.X - w) * 0.5f, 36f);
    }

    private bool IsSessionEligibleForPanel()
    {
        RunState? rs = Sts2ReflectionBridge.TryGetRunState();
        if (rs == null) return false;
        var rm = RunManager.Instance;
        if (rm == null) return false;
        bool isSolo = rm.IsSingleplayerOrFakeMultiplayer && rs.Players.Count <= 1;
        return !isSolo || _config.IncludeLocalPlayerForDebug;
    }

    private void RefreshNow(bool forceRebuild)
    {
        if (forceRebuild)
        {
            _lastFastFingerprint = TeammateDataCollector.ComputeFastStateFingerprint(_config);
            _hasFastFingerprint = true;
        }

        _snapshots = TeammateDataCollector.CollectSnapshots(_config);
        SyncVisibility();

        if (_snapshots.Count == 0 || !_panelWrapper.Visible)
        {
            _renderedFullSignature = 0;
            _renderedTabBodySignature = 0;
            return;
        }

        TeammateSnapshot? activeSnap = _snapshots.FirstOrDefault(s => s.NetId == _selectedPlayerNetId);
        if (activeSnap == null)
        {
            activeSnap = _snapshots[0];
            _selectedPlayerNetId = activeSnap.NetId;
        }

        if (_config.AutoSwitchTabByScene)
        {
            ApplySmartSceneTabSwitch(activeSnap);
        }

        int gridCols = CalculateGridColumns();
        int fullSig = HashCode.Combine(
            _snapshots.Count,
            _selectedPlayerNetId,
            activeSnap.ContentSignature,
            (int)_activeTab,
            (int)_pileFilter,
            _config.PanelCollapsed,
            gridCols);

        foreach (var s in _snapshots)
        {
            fullSig = HashCode.Combine(fullSig, s.NetId, s.ScreenLabel, s.HasPendingCardRewards, s.IsTargeting);
        }

        if (!forceRebuild && fullSig == _renderedFullSignature)
            return;

        _renderedFullSignature = fullSig;
        _headerTitleLabel.Text = _config.IncludeLocalPlayerForDebug ? "队友透视·预览" : "队友透视";

        bool needRebuildContent = false;
        if (!_config.PanelCollapsed)
        {
            int tabBodySig = ComputeActiveTabSignature(activeSnap, gridCols);
            needRebuildContent = forceRebuild || tabBodySig != _renderedTabBodySignature;
            _renderedTabBodySignature = tabBodySig;
        }
        // Header row (player/main tabs + info) is always refreshed, even while collapsed
        RebuildBody(activeSnap, rebuildTabContent: needRebuildContent);

        ClampPanelToViewport();
    }

    private int ComputeActiveTabSignature(TeammateSnapshot snap, int gridCols)
    {
        var h = new HashCode();
        h.Add(snap.NetId);
        h.Add((int)_activeTab);
        h.Add((int)_pileFilter);
        h.Add(snap.IsInCombat);
        h.Add(gridCols);

        switch (_activeTab)
        {
            case MainTab.Combat:
                var cards = _pileFilter switch
                {
                    CombatPileFilter.Hand => snap.Hand,
                    CombatPileFilter.Draw => snap.DrawPile,
                    CombatPileFilter.Discard => snap.DiscardPile,
                    CombatPileFilter.Exhaust => snap.ExhaustPile,
                    _ => snap.Hand
                };
                h.Add(snap.Hand.Count);
                h.Add(snap.DrawPile.Count);
                h.Add(snap.DiscardPile.Count);
                h.Add(snap.ExhaustPile.Count);
                foreach (var c in cards)
                {
                    h.Add(c.InstanceKey);
                    h.Add(c.Title);
                    h.Add(c.CostText);
                    h.Add(c.StarCost);
                    h.Add(c.IsHoveredByTeammate);
                    h.Add(c.IsTargetedByTeammate);
                    h.Add(c.ExtraBadge);
                    h.Add(c.PortraitTexture != null);
                }
                foreach (var p in snap.Powers) { h.Add(p.Title); h.Add(p.CounterText); }
                foreach (var o in snap.Orbs) { h.Add(o.Title); h.Add(o.CounterText); }
                foreach (var pt in snap.Potions) { h.Add(pt.Title); h.Add(pt.IsHoveredByTeammate); }
                break;

            case MainTab.Rewards:
                foreach (var rs in snap.RewardSets)
                {
                    h.Add(rs.SetId);
                    h.Add(rs.AllCompleted);
                    foreach (var cr in rs.CardRewards)
                    {
                        h.Add(cr.Title);
                        h.Add(cr.IsPopulated);
                        h.Add(cr.IsTakenOrSkipped);
                        foreach (var c in cr.Cards) { h.Add(c.Title); h.Add(c.IsHoveredByTeammate); h.Add(c.PortraitTexture != null); }
                    }
                    foreach (var o in rs.OtherRewards) { h.Add(o.Title); }
                }
                break;

            case MainTab.Room:
                var r = snap.RoomActivity;
                h.Add(r.Shop.IsAvailable);
                h.Add(r.Shop.CardRemovalStatus);
                foreach (var c in r.Shop.Cards) { h.Add(c.Title); h.Add(c.ExtraBadge); h.Add(c.IsHoveredByTeammate); h.Add(c.PortraitTexture != null); }
                foreach (var it in r.Shop.RelicsAndPotions) { h.Add(it.Title); h.Add(it.CounterText); h.Add(it.IconTexture != null); }
                h.Add(r.RestSiteSummary);
                foreach (var it in r.RestSiteOptions) { h.Add(it.Title); h.Add(it.CounterText); h.Add(it.IconTexture != null); }
                h.Add(r.EventTitle);
                h.Add(r.EventVoteSummary);
                foreach (var it in r.EventOptions) { h.Add(it.Title); h.Add(it.CounterText); h.Add(it.IconTexture != null); }
                h.Add(r.TreasureVoteSummary);
                foreach (var it in r.TreasureRelics) { h.Add(it.Title); h.Add(it.CounterText); h.Add(it.IconTexture != null); }
                break;
        }

        return h.ToHashCode();
    }

    private void ApplySmartSceneTabSwitch(TeammateSnapshot snap)
    {
        AutoSceneCategory scene;
        string sceneToken;

        bool hasRewards = snap.HasPendingCardRewards
                          || snap.RewardSets.Count > 0
                          || snap.ScreenType is NetScreenType.Rewards or NetScreenType.CardSelection;

        bool hasRoomActivity = snap.RoomActivity.Shop.IsAvailable
                               || snap.RoomActivity.EventOptions.Count > 0
                               || !string.IsNullOrEmpty(snap.RoomActivity.EventTitle)
                               || snap.RoomActivity.RestSiteOptions.Count > 0
                               || snap.RoomActivity.TreasureRelics.Count > 0
                               || snap.ScreenType == NetScreenType.SharedRelicPicking;

        if (snap.IsInCombat)
        {
            scene = AutoSceneCategory.Combat;
            sceneToken = "combat";
        }
        else if (hasRewards)
        {
            scene = AutoSceneCategory.Rewards;
            sceneToken = snap.RewardSets.Count > 0 ? $"rewards:{snap.RewardSets[0].SetId}" : "rewards";
        }
        else if (hasRoomActivity)
        {
            scene = AutoSceneCategory.Room;
            if (snap.RoomActivity.Shop.IsAvailable)
                sceneToken = "room:shop";
            else if (!string.IsNullOrEmpty(snap.RoomActivity.EventTitle) || snap.RoomActivity.EventOptions.Count > 0)
                sceneToken = $"room:event:{snap.RoomActivity.EventTitle}";
            else if (snap.RoomActivity.RestSiteOptions.Count > 0)
                sceneToken = "room:rest";
            else
                sceneToken = "room:treasure";
        }
        else
        {
            scene = AutoSceneCategory.None;
            sceneToken = string.Empty;
        }

        // Only auto-switch when entering a new scene/room so manual tab clicks within the same scene are respected
        if (scene != AutoSceneCategory.None && (scene != _lastAutoScene || sceneToken != _lastAutoSceneToken))
        {
            switch (scene)
            {
                case AutoSceneCategory.Combat:
                    _activeTab = MainTab.Combat;
                    _pileFilter = CombatPileFilter.Hand;
                    _scrollArea.ScrollVertical = 0;
                    break;
                case AutoSceneCategory.Rewards:
                    _activeTab = MainTab.Rewards;
                    _scrollArea.ScrollVertical = 0;
                    break;
                case AutoSceneCategory.Room:
                    _activeTab = MainTab.Room;
                    _scrollArea.ScrollVertical = 0;
                    break;
            }
        }

        _lastAutoScene = scene;
        _lastAutoSceneToken = sceneToken;
    }

    private void RebuildBody(TeammateSnapshot active, bool rebuildTabContent)
    {
        // 1. Teammate selector (inline in header row)
        ClearChildren(_playerTabsRow);
        foreach (var s in _snapshots)
        {
            bool isSel = s.NetId == active.NetId;
            string alert = s.HasPendingCardRewards && !s.IsInCombat ? " ★" : (s.IsTargeting ? " 🎯" : "");
            var btn = UiThemeFactory.CreateTabButton($"{s.DisplayName}{alert}", isSel, s.CharacterColor);
            btn.AddThemeFontSizeOverride("font_size", 12);
            ulong targetId = s.NetId;
            btn.Pressed += () =>
            {
                _selectedPlayerNetId = targetId;
                _scrollArea.ScrollVertical = 0;
                RefreshNow(forceRebuild: true);
            };
            _playerTabsRow.AddChild(btn);
        }

        // 2. Main tabs (inline in header row; native game already covers Master Deck)
        ClearChildren(_mainTabsRow);
        int rewardBadgeCount = active.RewardSets.Sum(r => r.CardRewards.Count(c => !c.IsTakenOrSkipped));
        AddMainTabButton($"战斗 ({active.Hand.Count})", MainTab.Combat);
        AddMainTabButton(rewardBadgeCount > 0 ? $"选牌 ({rewardBadgeCount})" : "选牌/奖励", MainTab.Rewards);
        AddMainTabButton("房间动态", MainTab.Room);

        // 3. Compact info (screen badge, gold, Osty HP, live hover). HP/Energy/Block are shown natively.
        RebuildHeaderInfo(active);

        if (_config.PanelCollapsed)
            return;

        // 4. Row 2: combat pile filter (only on Combat tab while in combat)
        RebuildPileRow(active);

        if (!rebuildTabContent)
            return;

        // 5. Card strip content (preserve scroll offset so browsing never jumps back to top)
        int prevScroll = _scrollArea.ScrollVertical;
        _tooltip.HideTooltip();
        ClearChildren(_tabContentBox);
        switch (_activeTab)
        {
            case MainTab.Combat:
                BuildCombatTab(active);
                break;
            case MainTab.Rewards:
                BuildRewardsTab(active);
                break;
            case MainTab.Room:
                BuildRoomTab(active);
                break;
        }

        if (prevScroll > 0)
        {
            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(_scrollArea))
                {
                    _scrollArea.ScrollVertical = prevScroll;
                }
            }).CallDeferred();
        }
    }

    private void RebuildHeaderInfo(TeammateSnapshot active)
    {
        ClearChildren(_headerInfoRow);

        _headerInfoRow.AddChild(CreateColoredStatPill(active.ScreenLabel, active.ScreenBadgeColor, fontSize: 11));

        _headerInfoRow.AddChild(CreateColoredStatPill(
            $"💰 {active.Gold}G",
            new Color(1.0f, 0.84f, 0.22f),
            bgOverride: new Color(0.28f, 0.21f, 0.05f, 0.94f),
            textOverride: new Color(1.0f, 0.93f, 0.46f),
            fontSize: 12));

        // Teammate's Osty HP is NOT shown by the native UI, so keep it here
        if (active.HasCompanion)
        {
            _headerInfoRow.AddChild(CreateCompanionHpBar(active.CompanionHp, active.CompanionMaxHp, active.CompanionBlock));
        }

        if (!string.IsNullOrWhiteSpace(active.HoveredSummary))
        {
            Color hoverAccent = active.IsTargeting
                ? new Color(1.0f, 0.44f, 0.36f)
                : new Color(1.0f, 0.84f, 0.34f);
            var hoverLabel = new Label
            {
                Text = $"{(active.IsTargeting ? "🎯 瞄准：" : "👁 在看：")}{active.HoveredSummary}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            hoverLabel.AddThemeFontSizeOverride("font_size", 12);
            hoverLabel.AddThemeColorOverride("font_color", hoverAccent.Lerp(Colors.White, 0.35f));
            _headerInfoRow.AddChild(hoverLabel);
        }
    }

    private void RebuildPileRow(TeammateSnapshot active)
    {
        ClearChildren(_pileRow);
        bool showPiles = _activeTab == MainTab.Combat && active.IsInCombat;
        if (showPiles)
        {
            AddPileFilterButton($"手牌 {active.Hand.Count}", CombatPileFilter.Hand);
            AddPileFilterButton($"抽牌 {active.DrawPile.Count}", CombatPileFilter.Draw);
            AddPileFilterButton($"弃牌 {active.DiscardPile.Count}", CombatPileFilter.Discard);
            AddPileFilterButton($"消耗 {active.ExhaustPile.Count}", CombatPileFilter.Exhaust);
        }
        _subRow.Visible = showPiles;
    }

    private static Control CreateHeaderDivider()
    {
        return new ColorRect
        {
            CustomMinimumSize = new Vector2(1f, 18f),
            Color = new Color(0.84f, 0.70f, 0.38f, 0.35f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    private static Control CreateCompanionHpBar(int currentHp, int maxHp, int block)
    {
        float ratio = maxHp > 0 ? Math.Clamp((float)currentHp / maxHp, 0f, 1f) : 0f;
        bool isLow = ratio < 0.35f;

        Color borderCol = isLow ? new Color(1.0f, 0.36f, 0.50f, 0.98f) : new Color(0.72f, 0.56f, 0.98f, 0.92f);
        Color fillCol = isLow ? new Color(0.58f, 0.12f, 0.30f, 0.85f) : new Color(0.36f, 0.22f, 0.62f, 0.82f);
        Color textCol = new Color(0.94f, 0.90f, 1.0f);

        var outer = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(block > 0 ? 150f : 124f, 22f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        outer.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.07f, 0.18f, 0.92f),
            BorderColor = borderCol,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 1,
            ContentMarginRight = 1,
            ContentMarginTop = 1,
            ContentMarginBottom = 1
        });

        var inner = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            ClipContents = true
        };

        inner.AddChild(new ColorRect
        {
            Color = fillCol,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = ratio,
            AnchorBottom = 1f
        });

        var lbl = new Label
        {
            Text = $"奥斯蒂 {currentHp}/{maxHp}" + (block > 0 ? $"  +{block}盾" : ""),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", textCol);
        inner.AddChild(lbl);

        outer.AddChild(inner);
        return outer;
    }

    private static Control CreateColoredStatPill(
        string text,
        Color accent,
        Color? bgOverride = null,
        Color? textOverride = null,
        int fontSize = 12)
    {
        var pill = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        Color bg = bgOverride ?? new Color(accent.R * 0.22f, accent.G * 0.22f, accent.B * 0.22f, 0.90f);
        pill.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateStatPillStyle(accent with { A = 0.86f }, bg));

        var lbl = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", textOverride ?? accent.Lerp(Colors.White, 0.35f));
        pill.AddChild(lbl);
        return pill;
    }

    private void AddMainTabButton(string label, MainTab tab)
    {
        var btn = UiThemeFactory.CreateTabButton(label, _activeTab == tab);
        btn.AddThemeFontSizeOverride("font_size", 12);
        btn.Pressed += () =>
        {
            _activeTab = tab;
            _scrollArea.ScrollVertical = 0;
            if (_config.PanelCollapsed)
            {
                SetCollapsed(false, save: true, refresh: false);
            }
            RefreshNow(forceRebuild: true);
        };
        _mainTabsRow.AddChild(btn);
    }

    private void BuildCombatTab(TeammateSnapshot snap)
    {
        if (!snap.IsInCombat)
        {
            AddEmptyNotice("当前不在战斗中 · 可切换「选牌/奖励」或「房间动态」查看三选一、商店、营火与事件。");
            return;
        }

        var cards = _pileFilter switch
        {
            CombatPileFilter.Hand => snap.Hand,
            CombatPileFilter.Draw => snap.DrawPile,
            CombatPileFilter.Discard => snap.DiscardPile,
            CombatPileFilter.Exhaust => snap.ExhaustPile,
            _ => snap.Hand
        };

        if (cards.Count == 0)
        {
            AddEmptyNotice("该牌堆当前为空。");
        }
        else
        {
            AddCardCollection(cards);
        }

        // Below the card row: scroll down / drag bottom edge to reveal
        if (snap.Powers.Count > 0)
        {
            AddSectionHeader($"状态 / 能力 ({snap.Powers.Count})");
            _tabContentBox.AddChild(CreateChipFlow(snap.Powers));
        }

        if (snap.Orbs.Count > 0)
        {
            AddSectionHeader($"充能球 ({snap.Orbs.Count})");
            _tabContentBox.AddChild(CreateChipFlow(snap.Orbs));
        }

        if (snap.Potions.Count > 0)
        {
            AddSectionHeader($"携带药水 ({snap.Potions.Count})");
            _tabContentBox.AddChild(CreateChipFlow(snap.Potions));
        }
    }

    private void AddPileFilterButton(string text, CombatPileFilter filter)
    {
        var btn = UiThemeFactory.CreateTabButton(text, _pileFilter == filter, new Color(0.45f, 0.78f, 0.98f));
        btn.AddThemeFontSizeOverride("font_size", 12);
        btn.CustomMinimumSize = new Vector2(72f, 0f);
        btn.Pressed += () =>
        {
            _pileFilter = filter;
            _scrollArea.ScrollVertical = 0;
            RefreshNow(forceRebuild: true);
        };
        _pileRow.AddChild(btn);
    }

    private void BuildRewardsTab(TeammateSnapshot snap)
    {
        if (snap.RewardSets.Count == 0)
        {
            AddEmptyNotice("队友当前没有待处理的战后/额外选牌奖励。\n（当战斗结算、星象仪或事件触发选牌奖励时会在此实时显示）");
            return;
        }

        foreach (var set in snap.RewardSets)
        {
            foreach (var cr in set.CardRewards)
            {
                AddSectionHeader(cr.Title);
                if (!cr.IsPopulated)
                {
                    AddEmptyNotice("队友尚未点开此条卡牌奖励，点开瞬间将实时同步全部候选卡。");
                }
                else if (cr.Cards.Count == 0)
                {
                    AddEmptyNotice("无候选卡牌。");
                }
                else
                {
                    AddCardCollection(cr.Cards);
                }
            }

            if (set.OtherRewards.Count > 0)
            {
                AddSectionHeader("同组遗物 / 药水 / 金币奖励");
                _tabContentBox.AddChild(CreateChipFlow(set.OtherRewards));
            }
        }
    }

    private void BuildRoomTab(TeammateSnapshot snap)
    {
        var room = snap.RoomActivity;
        bool anyContent = false;

        if (room.Shop.IsAvailable)
        {
            anyContent = true;
            AddSectionHeader((room.Shop.IsBlitz ? "极速商店货架" : "队友商店货架") +
                             (string.IsNullOrEmpty(room.Shop.CardRemovalStatus) ? "" : $" · {room.Shop.CardRemovalStatus}"));
            AddCardCollection(room.Shop.Cards);
            if (room.Shop.RelicsAndPotions.Count > 0)
            {
                AddSectionHeader("商店遗物与药水");
                _tabContentBox.AddChild(CreateChipFlow(room.Shop.RelicsAndPotions));
            }
        }

        if (room.RestSiteOptions.Count > 0)
        {
            anyContent = true;
            AddSectionHeader(string.IsNullOrEmpty(room.RestSiteSummary) ? "营火休息处选项" : room.RestSiteSummary);
            _tabContentBox.AddChild(CreateChipFlow(room.RestSiteOptions));
        }

        if (room.EventOptions.Count > 0 || !string.IsNullOrEmpty(room.EventTitle))
        {
            anyContent = true;
            string evHeader = string.IsNullOrEmpty(room.EventTitle) ? "事件 / 先古选项" : $"事件 / 先古：{room.EventTitle}";
            if (!string.IsNullOrEmpty(room.EventVoteSummary)) evHeader += $" ({room.EventVoteSummary})";
            AddSectionHeader(evHeader);
            if (room.EventOptions.Count > 0)
            {
                _tabContentBox.AddChild(CreateChipFlow(room.EventOptions));
            }
            else
            {
                AddEmptyNotice("正在浏览事件 / 先古对话，选项出现后将实时同步。");
            }
        }

        if (room.TreasureRelics.Count > 0)
        {
            anyContent = true;
            string trHeader = string.IsNullOrEmpty(room.TreasureVoteSummary)
                ? "宝箱共享遗物"
                : $"宝箱遗物 · {room.TreasureVoteSummary}";
            AddSectionHeader(trHeader);
            _tabContentBox.AddChild(CreateChipFlow(room.TreasureRelics));
        }

        if (!anyContent)
        {
            AddEmptyNotice($"队友当前状态：{snap.ScreenLabel}\n进入商店、营火、事件或宝箱房时，会自动在此同步队友货架与投票抉择。");
        }
    }

    private void AddCardCollection(IReadOnlyList<CardEntrySnapshot> cards)
    {
        if (cards.Count == 0) return;

        // Always card-art tiles; fixed tile width so 3-card rewards don't stretch across the strip
        int cols = CalculateGridColumns();
        float innerWidth = GetCardAreaWidth();
        float tileWidth = Math.Max(80f, (innerWidth - (cols - 1) * GridGap) / cols);

        var grid = new GridContainer
        {
            Columns = cols,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        grid.AddThemeConstantOverride("h_separation", (int)GridGap);
        grid.AddThemeConstantOverride("v_separation", (int)GridGap);

        foreach (var card in cards)
        {
            grid.AddChild(TeammateCardWidget.CreateCardGridTile(card, _tooltip, tileWidth));
        }
        _tabContentBox.AddChild(grid);
    }

    private float GetCardAreaWidth()
    {
        float w = _panelWrapper != null && GodotObject.IsInstanceValid(_panelWrapper) && _panelWrapper.Size.X > 1f
            ? _panelWrapper.Size.X
            : _config.PanelWidth;
        // main panel border+margins (24) + reserve for vertical scrollbar (12)
        return Math.Max(200f, w - 36f);
    }

    private int CalculateGridColumns()
    {
        float innerW = GetCardAreaWidth();
        return Math.Clamp((int)Math.Floor((innerW + GridGap) / (MinTileWidth + GridGap)), 2, 16);
    }

    private FlowContainer CreateChipFlow(IReadOnlyList<ItemBadgeSnapshot> items)
    {
        var flow = new HFlowContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 5);
        foreach (var item in items)
        {
            flow.AddChild(TeammateCardWidget.CreateItemChip(item, _tooltip));
        }
        return flow;
    }

    private void AddSectionHeader(string text)
    {
        var lbl = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", new Color(0.96f, 0.83f, 0.44f));
        _tabContentBox.AddChild(lbl);
    }

    private void AddEmptyNotice(string text)
    {
        var box = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        box.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateSectionBoxStyle());

        var lbl = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", new Color(0.70f, 0.76f, 0.86f));
        box.AddChild(lbl);
        _tabContentBox.AddChild(box);
    }

    private void SetCollapsed(bool collapsed, bool save, bool refresh)
    {
        _config.PanelCollapsed = collapsed;
        _bodyRoot.Visible = !collapsed;
        _leftResizeStrip.Visible = !collapsed;
        _rightResizeStrip.Visible = !collapsed;
        _bottomResizeStrip.Visible = !collapsed;
        _cornerResizeHitbox.Visible = !collapsed;
        _collapseBtn.Text = collapsed ? "展开" : "收起";
        _tooltip.HideTooltip();
        ApplyPanelSize();
        if (save) _config.Save();
        if (refresh) RefreshNow(forceRebuild: true);
    }

    private void CycleOpacity()
    {
        _config.PanelOpacity = _config.PanelOpacity switch
        {
            >= 0.90f => 0.74f,
            >= 0.70f => 0.56f,
            _ => 0.92f
        };
        _mainPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.CreateMainPanelStyle(_config.PanelOpacity));
        _config.Save();
    }

    private void SyncVisibility()
    {
        bool shouldShow = _config.PanelVisible && _snapshots.Count > 0;
        if (_panelWrapper.Visible != shouldShow)
        {
            _panelWrapper.Visible = shouldShow;
            if (shouldShow)
            {
                ApplyPanelSize();
                ApplySavedOrDefaultPosition();
            }
            else
            {
                _tooltip.HideTooltip();
            }
        }
        RefreshPauseMenuButton(_activePauseMenu);
    }

    private void OnSceneTreeNodeAdded(Node node)
    {
        if (node is NPauseMenu pauseMenu)
        {
            Callable.From(() => AttachToPauseMenu(pauseMenu)).CallDeferred();
        }
    }

    private void ScanExistingPauseMenus(Node root)
    {
        try
        {
            if (root is NPauseMenu menu)
            {
                AttachToPauseMenu(menu);
            }
            foreach (Node child in root.GetChildren())
            {
                ScanExistingPauseMenus(child);
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("ScanPauseMenus", "Error scanning existing NPauseMenu nodes", ex);
        }
    }

    private void AttachToPauseMenu(NPauseMenu menu)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(menu))
                return;

            Control? container = Sts2ReflectionBridge.GetPauseMenuButtonContainer(menu);
            if (container == null || !GodotObject.IsInstanceValid(container))
                return;

            NPauseMenuButton? toggleBtn = container.GetNodeOrNull<NPauseMenuButton>(PauseMenuToggleButtonName);
            if (toggleBtn == null)
            {
                NPauseMenuButton? saveAndQuitBtn = Sts2ReflectionBridge.GetPauseMenuSaveAndQuitButton(menu);
                NPauseMenuButton? template = saveAndQuitBtn ?? Sts2ReflectionBridge.GetPauseMenuResumeButton(menu);
                if (template == null || !GodotObject.IsInstanceValid(template))
                    return;

                const int dupFlags = (int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation);
                if (template.Duplicate(dupFlags) is not NPauseMenuButton created)
                    return;

                created.Name = PauseMenuToggleButtonName;
                container.AddChild(created);

                // Place right above Save & Quit so it stays easy to reach and doesn't collide with other pause menu mods.
                if (saveAndQuitBtn != null && saveAndQuitBtn.GetParent() == container)
                {
                    container.MoveChild(created, saveAndQuitBtn.GetIndex());
                }

                created.Connect(
                    NClickableControl.SignalName.Released,
                    Callable.From<NButton>(_ => OnPauseMenuTogglePressed(menu)));

                toggleBtn = created;
                ModLog.Info("Injected CoopVision toggle button into NPauseMenu (0 Harmony).");
            }

            _activePauseMenu = menu;
            ulong id = menu.GetInstanceId();
            if (_hookedPauseMenus.Add(id))
            {
                menu.VisibilityChanged += () => RefreshPauseMenuButton(menu);
                menu.TreeExiting += () =>
                {
                    _hookedPauseMenus.Remove(id);
                    if (_activePauseMenu == menu)
                    {
                        _activePauseMenu = null;
                    }
                };
            }

            RefreshPauseMenuButton(menu);
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("AttachPauseMenu", "Failed injecting CoopVision button into NPauseMenu", ex);
        }
    }

    private void RefreshPauseMenuButton(NPauseMenu? menu)
    {
        try
        {
            if (menu == null || !GodotObject.IsInstanceValid(menu))
                return;

            Control? container = Sts2ReflectionBridge.GetPauseMenuButtonContainer(menu);
            NPauseMenuButton? btn = container?.GetNodeOrNull<NPauseMenuButton>(PauseMenuToggleButtonName);
            if (btn == null || !GodotObject.IsInstanceValid(btn))
                return;

            TryGetRunMode(out bool inRun, out bool isSolo);
            if (!inRun)
            {
                btn.Visible = false;
                return;
            }

            btn.Visible = true;
            btn.Enable();

            bool isZh = IsChineseLocale();
            string text;
            if (isSolo)
            {
                bool previewOn = _config.IncludeLocalPlayerForDebug && _config.PanelVisible;
                text = isZh
                    ? (previewOn ? "队友透视(预览)：开启" : "队友透视(预览)：关闭")
                    : (previewOn ? "CoopVision (Preview): ON" : "CoopVision (Preview): OFF");
            }
            else
            {
                text = isZh
                    ? (_config.PanelVisible ? "队友透视：开启" : "队友透视：关闭")
                    : (_config.PanelVisible ? "CoopVision: ON" : "CoopVision: OFF");
            }

            Sts2ReflectionBridge.GetPauseMenuButtonLabel(btn)?.SetTextAutoSize(text);
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("RefreshPauseMenuBtn", "Failed refreshing CoopVision pause menu button", ex);
        }
    }

    private void OnPauseMenuTogglePressed(NPauseMenu menu)
    {
        try
        {
            TryGetRunMode(out bool inRun, out bool isSolo);
            if (!inRun)
                return;

            if (isSolo)
            {
                bool previewOn = _config.IncludeLocalPlayerForDebug && _config.PanelVisible;
                if (previewOn)
                {
                    _config.IncludeLocalPlayerForDebug = false;
                    _tooltip.HideTooltip();
                    _config.Save();
                    RefreshNow(forceRebuild: true);
                    ShowToast("CoopVision 单人调试预览：已关闭");
                }
                else
                {
                    _config.IncludeLocalPlayerForDebug = true;
                    _config.PanelVisible = true;
                    SetCollapsed(false, save: false, refresh: false);
                    _config.Save();
                    RefreshNow(forceRebuild: true);
                    ShowToast("CoopVision 单人调试预览：已开启");
                }
                ModLog.Info($"Pause menu toggled solo preview: IncludeLocalPlayerForDebug={_config.IncludeLocalPlayerForDebug}, PanelVisible={_config.PanelVisible}");
            }
            else
            {
                HandleMainPanelToggle();
            }

            RefreshPauseMenuButton(menu);
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("PauseMenuTogglePress", "Failed handling CoopVision pause menu button press", ex);
        }
    }

    private static void TryGetRunMode(out bool inRun, out bool isSolo)
    {
        RunState? rs = Sts2ReflectionBridge.TryGetRunState();
        var rm = RunManager.Instance;
        inRun = rs != null && rm != null;
        isSolo = inRun && rm!.IsSingleplayerOrFakeMultiplayer && rs!.Players.Count <= 1;
    }

    private static bool IsChineseLocale()
    {
        try
        {
            string locale = TranslationServer.GetLocale() ?? string.Empty;
            return locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    private void OnHeaderGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed && mb.DoubleClick)
            {
                // Double-click header: snap back to the default top-center position
                _isDragging = false;
                _config.PanelX = -1f;
                _config.PanelY = ModConfig.DefaultPanelY;
                ApplySavedOrDefaultPosition();
                _config.Save();
                return;
            }

            if (mb.Pressed)
            {
                _isDragging = true;
                _dragOffset = mb.GlobalPosition - _panelWrapper.GlobalPosition;
            }
            else if (_isDragging)
            {
                _isDragging = false;
                _config.PanelX = _panelWrapper.Position.X;
                _config.PanelY = _panelWrapper.Position.Y;
                _config.Save();
            }
        }
        else if (@event is InputEventMouseMotion mm && _isDragging)
        {
            _panelWrapper.GlobalPosition = mm.GlobalPosition - _dragOffset;
            ClampPanelToViewport();
        }
        else if (@event is InputEventScreenTouch st && st.Index == 0)
        {
            Vector2 globalPos = _headerPanel.GetGlobalTransformWithCanvas() * st.Position;
            if (st.Pressed)
            {
                _isDragging = true;
                _dragOffset = globalPos - _panelWrapper.GlobalPosition;
            }
            else if (_isDragging)
            {
                _isDragging = false;
                _config.PanelX = _panelWrapper.Position.X;
                _config.PanelY = _panelWrapper.Position.Y;
                _config.Save();
            }
        }
        else if (@event is InputEventScreenDrag sd && sd.Index == 0 && _isDragging)
        {
            Vector2 globalPos = _headerPanel.GetGlobalTransformWithCanvas() * sd.Position;
            _panelWrapper.GlobalPosition = globalPos - _dragOffset;
            ClampPanelToViewport();
        }
    }

    private void OnResizeHandleGuiInput(Control handle, InputEvent @event, ResizeEdges edges)
    {
        if (_config.PanelCollapsed) return;

        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                BeginResize(edges, mb.GlobalPosition);
            }
            else if (_activeResize != ResizeEdges.None)
            {
                EndResize();
            }
        }
        else if (@event is InputEventMouseMotion mm && _activeResize != ResizeEdges.None)
        {
            UpdateResize(mm.GlobalPosition);
        }
        else if (@event is InputEventScreenTouch st && st.Index == 0)
        {
            Vector2 globalPos = handle.GetGlobalTransformWithCanvas() * st.Position;
            if (st.Pressed)
            {
                BeginResize(edges, globalPos);
            }
            else if (_activeResize != ResizeEdges.None)
            {
                EndResize();
            }
        }
        else if (@event is InputEventScreenDrag sd && sd.Index == 0 && _activeResize != ResizeEdges.None)
        {
            Vector2 globalPos = handle.GetGlobalTransformWithCanvas() * sd.Position;
            UpdateResize(globalPos);
        }
    }

    private void BeginResize(ResizeEdges edges, Vector2 globalPointerPos)
    {
        _activeResize = edges;
        _resizeStartMouse = globalPointerPos;
        _resizeStartSize = _panelWrapper.Size;
        _resizeStartPos = _panelWrapper.Position;
        _tooltip.HideTooltip();
    }

    private void EndResize()
    {
        _activeResize = ResizeEdges.None;
        _config.PanelX = _panelWrapper.Position.X;
        _config.PanelY = _panelWrapper.Position.Y;
        _config.Save();
        RefreshNow(forceRebuild: true); // restores header title
    }

    private void UpdateResize(Vector2 globalPointerPos)
    {
        Viewport? vp = RootLayer.GetViewport();
        Vector2 vpSize = vp?.GetVisibleRect().Size ?? new Vector2(1920f, 1080f);
        Vector2 delta = globalPointerPos - _resizeStartMouse;

        float maxAllowedW = GetMaxPanelWidth(vpSize);
        float minW = Math.Min(ModConfig.MinPanelWidth, maxAllowedW);
        float maxAllowedH = Math.Clamp(vpSize.Y - _panelWrapper.Position.Y - 10f, ModConfig.MinPanelHeight, ModConfig.MaxPanelHeight);

        if ((_activeResize & ResizeEdges.Left) != 0)
        {
            float rightEdge = _resizeStartPos.X + _resizeStartSize.X;
            float newW = Math.Clamp(_resizeStartSize.X - delta.X, minW, Math.Max(minW, Math.Min(maxAllowedW, rightEdge - 8f)));
            _config.PanelWidth = newW;
            _panelWrapper.Position = new Vector2(Math.Max(8f, rightEdge - newW), _panelWrapper.Position.Y);
        }
        else if ((_activeResize & ResizeEdges.Right) != 0)
        {
            float newW = Math.Clamp(_resizeStartSize.X + delta.X, minW, maxAllowedW);
            _config.PanelWidth = newW;
            if (_panelWrapper.Position.X + newW > vpSize.X - 8f)
            {
                _panelWrapper.Position = new Vector2(Math.Max(8f, vpSize.X - newW - 8f), _panelWrapper.Position.Y);
            }
        }

        if ((_activeResize & ResizeEdges.Bottom) != 0)
        {
            _config.PanelHeight = Math.Clamp(_resizeStartSize.Y + delta.Y, ModConfig.MinPanelHeight, maxAllowedH);
        }

        ApplyPanelSize();
        ClampPanelToViewport();

        int newCols = CalculateGridColumns();
        _headerTitleLabel.Text = $"尺寸 {(int)_config.PanelWidth}×{(int)_config.PanelHeight} · 每行 {newCols} 张";
        if (newCols != _lastGridColumns)
        {
            _lastGridColumns = newCols;
            RefreshNow(forceRebuild: true);
            _headerTitleLabel.Text = $"尺寸 {(int)_config.PanelWidth}×{(int)_config.PanelHeight} · 每行 {newCols} 张";
        }
    }

    private static float GetMaxPanelWidth(Vector2 vpSize) => Math.Max(320f, vpSize.X - 16f);

    private void ApplyPanelSize()
    {
        Viewport? vp = RootLayer.GetViewport();
        Vector2 vpSize = vp?.GetVisibleRect().Size ?? new Vector2(1920f, 1080f);
        float maxW = GetMaxPanelWidth(vpSize);
        float maxH = Math.Clamp(vpSize.Y - 24f, ModConfig.MinPanelHeight, ModConfig.MaxPanelHeight);

        float w = Math.Clamp(_config.PanelWidth, Math.Min(ModConfig.MinPanelWidth, maxW), maxW);
        float h = _config.PanelCollapsed
            ? Math.Max(46f, _headerPanel.GetCombinedMinimumSize().Y + 18f)
            : Math.Clamp(_config.PanelHeight, ModConfig.MinPanelHeight, maxH);

        _panelWrapper.Size = new Vector2(w, h);
    }

    private void ApplySavedOrDefaultPosition()
    {
        Viewport? vp = RootLayer.GetViewport();
        Vector2 vpSize = vp?.GetVisibleRect().Size ?? new Vector2(1920, 1080);
        float w = _panelWrapper.Size.X > 1f ? _panelWrapper.Size.X : _config.PanelWidth;

        // PanelX < 0 => horizontally centered (default); otherwise the user's dragged position
        float x = _config.PanelX >= 0
            ? _config.PanelX
            : (vpSize.X - w) * 0.5f;
        float y = _config.PanelY >= 0 ? _config.PanelY : ModConfig.DefaultPanelY;

        _panelWrapper.Position = new Vector2(x, y);
        ClampPanelToViewport();
    }

    private void ClampPanelToViewport()
    {
        Viewport? vp = RootLayer.GetViewport();
        if (vp == null) return;
        Vector2 vpSize = vp.GetVisibleRect().Size;
        if (vpSize.X <= 100 || vpSize.Y <= 100) return;

        float width = _panelWrapper.Size.X > 1f ? _panelWrapper.Size.X : _config.PanelWidth;
        float height = Math.Max(_panelWrapper.Size.Y, 46f);

        float x = Math.Clamp(_panelWrapper.Position.X, 8f, Math.Max(8f, vpSize.X - width - 8f));
        float y = Math.Clamp(_panelWrapper.Position.Y, 8f, Math.Max(8f, vpSize.Y - Math.Min(height, 120f) - 8f));
        _panelWrapper.Position = new Vector2(x, y);
    }

    private static void ClearChildren(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
