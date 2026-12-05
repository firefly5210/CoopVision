using System.Text.Json;
using System.Text.Json.Serialization;
using CoopVision.Util;
using Godot;

namespace CoopVision.Config;

public sealed class ModConfig
{
    public string ToggleHotkey { get; set; } = "F10";
    public bool PanelVisible { get; set; } = true;
    public bool PanelCollapsed { get; set; } = false;
    public bool EnableHoverPeek { get; set; } = true;
    public bool AutoSwitchTabByScene { get; set; } = true;
    public bool IncludeLocalPlayerForDebug { get; set; } = false;
    public float PanelOpacity { get; set; } = 0.92f;
    public float PanelX { get; set; } = -1f;
    public float PanelY { get; set; } = DefaultPanelY;
    public float PanelWidth { get; set; } = DefaultPanelWidth;
    public float PanelHeight { get; set; } = DefaultPanelHeight;
    /// <summary>Legacy (v1.1.x). Card tiles are always used since v1.2.0; kept only for config compatibility.</summary>
    public string CardViewMode { get; set; } = "grid";
    /// <summary>Layout schema version. 0/1 = old vertical panel (missing field in v1.1.x JSON), migrated to v2 top-center strip.</summary>
    public int LayoutVersion { get; set; } = 0;

    public const int CurrentLayoutVersion = 2;
    public const float DefaultPanelWidth = 1100f;
    public const float DefaultPanelHeight = 176f;
    public const float DefaultPanelY = 78f;
    public const float MinPanelWidth = 600f;
    public const float MinPanelHeight = 130f;
    public const float MaxPanelHeight = 700f;

    [JsonIgnore]
    public string ConfigFilePath { get; private set; } = string.Empty;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ModConfig Load(string modDirectory)
    {
        string path = Path.Combine(modDirectory, "config.json");
        ModConfig cfg = new() { ConfigFilePath = path };
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<ModConfig>(json, JsonOptions);
                if (loaded != null)
                {
                    cfg = loaded;
                    cfg.ConfigFilePath = path;
                }
            }
            else
            {
                cfg.LayoutVersion = CurrentLayoutVersion;
                cfg.Save();
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("ConfigLoad", "Failed to read config.json, using defaults", ex);
        }

        cfg.PanelOpacity = Math.Clamp(cfg.PanelOpacity, 0.45f, 1.0f);
        bool migrated = false;
        if (cfg.LayoutVersion < CurrentLayoutVersion)
        {
            // v1.1.x vertical panel -> v1.2.0 top-center horizontal strip
            cfg.PanelWidth = DefaultPanelWidth;
            cfg.PanelHeight = DefaultPanelHeight;
            cfg.PanelX = -1f;
            cfg.PanelY = DefaultPanelY;
            cfg.LayoutVersion = CurrentLayoutVersion;
            migrated = true;
        }

        // Upper width bound depends on the live viewport; it is re-clamped in the overlay.
        cfg.PanelWidth = Math.Clamp(cfg.PanelWidth, MinPanelWidth, 3840f);
        cfg.PanelHeight = Math.Clamp(cfg.PanelHeight, MinPanelHeight, MaxPanelHeight);
        if (string.IsNullOrWhiteSpace(cfg.ToggleHotkey))
        {
            cfg.ToggleHotkey = "F10";
        }
        cfg.CardViewMode = "grid";
        if (migrated)
        {
            cfg.Save();
        }
        return cfg;
    }

    public void Save()
    {
        if (string.IsNullOrWhiteSpace(ConfigFilePath)) return;
        try
        {
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(ConfigFilePath, json);
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("ConfigSave", "Failed to save config.json", ex);
        }
    }

    public (Key Key, bool Ctrl, bool Shift, bool Alt) GetParsedHotkey()
    {
        string spec = (ToggleHotkey ?? "F10").Trim();
        bool needCtrl = false;
        bool needShift = false;
        bool needAlt = false;
        string keyToken = spec;

        if (spec.Contains('+'))
        {
            var parts = spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts[..^1])
            {
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    needCtrl = true;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    needShift = true;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    needAlt = true;
            }
            keyToken = parts[^1];
        }

        if (!Enum.TryParse<Key>(keyToken, ignoreCase: true, out Key targetKey))
        {
            targetKey = Key.F10;
        }

        return (targetKey, needCtrl, needShift, needAlt);
    }

    public bool MatchesHotkey(InputEventKey keyEvent)
    {
        if (!keyEvent.Pressed || keyEvent.Echo) return false;

        var (targetKey, needCtrl, needShift, needAlt) = GetParsedHotkey();
        Key actualKey = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
        return (actualKey == targetKey || keyEvent.PhysicalKeycode == targetKey)
               && keyEvent.CtrlPressed == needCtrl
               && keyEvent.ShiftPressed == needShift
               && keyEvent.AltPressed == needAlt;
    }
}
