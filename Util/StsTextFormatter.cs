using System.Text.RegularExpressions;
using MegaCrit.Sts2.Core.Localization;

namespace CoopVision.Util;

public static class StsTextFormatter
{
    private static readonly Dictionary<string, string> ColorTagMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gold"] = "#F5D06B",
        ["yellow"] = "#FFE875",
        ["blue"] = "#7CC8FF",
        ["aqua"] = "#68E8DF",
        ["green"] = "#7CE38B",
        ["red"] = "#FF7B7B",
        ["orange"] = "#FFB366",
        ["purple"] = "#C792EA",
        ["pink"] = "#FF9CE3"
    };

    private static readonly Regex StripCustomAnimTags = new(
        @"\[/?(?:sine|jitter|fade_in|fly_in|scramble|thinky_dots|ancient_banner)(?:=[^\]]*)?\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EnergyTagRegex = new(
        @"\[energy:(\d+)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex StarTagRegex = new(
        @"\[star:(\d+)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ColorOpenTagRegex = new(
        @"\[(gold|yellow|blue|aqua|green|red|orange|purple|pink)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ColorCloseTagRegex = new(
        @"\[/(?:gold|yellow|blue|aqua|green|red|orange|purple|pink)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex InlineImgTagRegex = new(
        @"\[img\](res://[^\[]+)\[/img\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex AllBbcodeRegex = new(
        @"\[[^\]]+\]",
        RegexOptions.Compiled);

    public static string SafeFormatLoc(LocString? loc)
    {
        if (loc == null) return string.Empty;
        try
        {
            if (loc.IsEmpty) return string.Empty;
            string formatted = loc.GetFormattedText();
            if (!string.IsNullOrWhiteSpace(formatted)) return formatted;
            return loc.GetRawText() ?? string.Empty;
        }
        catch
        {
            try
            {
                return loc.GetRawText() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    public static string ToGodotBbcode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        string s = raw;

        s = StripCustomAnimTags.Replace(s, string.Empty);
        s = EnergyTagRegex.Replace(s, "[color=#FFE066][b]$1能量[/b][/color]");
        s = StarTagRegex.Replace(s, "[color=#9EE6FF][b]$1星[/b][/color]");
        s = ColorOpenTagRegex.Replace(s, m => ColorTagMap.TryGetValue(m.Groups[1].Value, out string? hex) ? $"[color={hex}]" : m.Value);
        s = ColorCloseTagRegex.Replace(s, "[/color]");
        s = InlineImgTagRegex.Replace(s, "[img=18x18]$1[/img]");

        return s.Trim();
    }

    public static string ToPlainText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        string s = EnergyTagRegex.Replace(raw, "$1能量");
        s = StarTagRegex.Replace(s, "$1星");
        s = AllBbcodeRegex.Replace(s, string.Empty);
        return s.Replace("\r", "").Trim();
    }
}
