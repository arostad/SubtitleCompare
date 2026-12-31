namespace SubtitleCompare.Core.Ui;

/// <summary>
/// Hex colors for the themed resource keys. <c>Theme.Apply</c> writes these
/// into the WPF resource dictionary so a toggle restyles the whole chrome.
/// </summary>
public static class ThemePalette
{
    // The same solid difference colors are used in both themes.
    private const string DiffYellow = "#EFB100";
    private const string DiffGreen = "#00A63E";

    public static IReadOnlyDictionary<string, string> For(bool light) => light ? Light : Dark;

    public static readonly IReadOnlyDictionary<string, string> Light = WithSharedColors(true, new Dictionary<string, string>
    {
        ["SelectedBg"] = "#BBDEFB",
        ["SelectedBorder"] = "#64B5F6",
        ["ErrorFg"] = "#B71C1C",
        ["BannerBg"] = "#FFF3CD",
        ["BannerFg"] = "#5C4A00",
        ["BannerBorder"] = "#E0C36A",
        ["AboutFg"] = "#1A1A1A",
        ["AboutBg"] = "#FFFFFF",
        ["AboutFooterBg"] = "#F3F3F3",
        ["AboutFooterRule"] = "#E5E5E5",
        ["AboutTaglineFg"] = "#3B3B3B",
        ["AboutMutedFg"] = "#6B6B6B",
        ["LinkFg"] = "#005FB8",
        ["LinkPressedFg"] = "#00478A",
        ["AccentHoverBg"] = "#1A6FC2",
        ["SecondaryBorder"] = "#D0D0D0",
        ["SecondaryHoverBg"] = "#F5F5F5",
        ["SecondaryPressedBg"] = "#EBEBEB",
        ["InactiveSelectionBg"] = "#E3F2FD",
    });

    public static readonly IReadOnlyDictionary<string, string> Dark = WithSharedColors(false, new Dictionary<string, string>
    {
        ["SelectedBg"] = "#1E3A5F",
        ["SelectedBorder"] = "#64B5F6",
        ["ErrorFg"] = "#F28B82",
        ["BannerBg"] = "#3D3420",
        ["BannerFg"] = "#F5E6A8",
        ["BannerBorder"] = "#8A7340",
        ["CaptionFg"] = "#E6E6E6",
        ["AboutBg"] = "#2B2B2B",
        ["AboutFooterBg"] = "#202020",
        ["AboutFooterRule"] = "#1A1A1A",
        ["AboutFg"] = "#FFFFFF",
        ["AboutTaglineFg"] = "#C8C8C8",
        ["AboutMutedFg"] = "#9A9A9A",
        ["LinkFg"] = "#60CDFF",
        ["LinkPressedFg"] = "#82D8FF",
        ["AccentFg"] = "#101010",
        ["AccentHoverBg"] = "#4FC4FA",
        ["SecondaryBg"] = "#333333",
        ["SecondaryBorder"] = "#4A4A4A",
        ["SecondaryHoverBg"] = "#3D3D3D",
        ["SecondaryPressedBg"] = "#2E2E2E",
        ["InactiveSelectionBg"] = "#243044",
    });

    private static IReadOnlyDictionary<string, string> WithSharedColors(bool light, Dictionary<string, string> colors)
    {
        (string Key, string Source)[] shared =
        [
            ("AppBg", "AboutBg"),
            ("PanelBg", "AboutBg"),
            ("ChromeBg", "AboutBg"),
            ("StatusBg", "AboutBg"),
            ("BorderBrush", "SecondaryBorder"),
            ("MutedFg", "AboutMutedFg"),
            ("EqualFg", "AboutFg"),
            ("TimestampFg", "AboutTaglineFg"),
            ("RowBg", "AboutBg"),
            ("AltRowBg", "AboutBg"),
            ("GutterBg", "AboutFooterRule"),
            ("EmptyBg", "AboutBg"),
            ("EmptyFg", "AboutFg"),
            ("EmptyDash", "SecondaryBorder"),
            ("OverlayBg", "AboutBg"),
            ("ButtonBg", "SecondaryBg"),
            ("ButtonBorder", "SecondaryBorder"),
            ("ButtonFg", "SecondaryFg"),
            ("ComboBg", "SecondaryBg"),
            ("ComboFg", "SecondaryFg"),
            ("ButtonHover", "SecondaryHoverBg"),
            ("ComboHover", "SecondaryHoverBg"),
            ("ScrollTrack", "AboutBg"),
            ("ScrollThumb", "AboutMutedFg"),
            ("ScrollThumbHover", "AboutTaglineFg"),
        ];
        (string Key, string Source)[] duplicates = light
            ?
        [
            ("CaptionFg", "AboutFg"),
            ("AccentBg", "LinkFg"),
            ("AccentFg", "AboutBg"),
            ("AccentPressedBg", "LinkPressedFg"),
            ("SecondaryBg", "AboutBg"),
            ("SecondaryFg", "AboutFg"),
            ]
            :
        [
            ("AccentBg", "LinkFg"),
            ("AccentPressedBg", "LinkPressedFg"),
            ("SecondaryFg", "AboutFg"),
            ];
        foreach (var (key, source) in duplicates)
            colors[key] = colors[source];
        foreach (var (key, source) in shared)
            colors[key] = colors[source];
        colors["ChangedBg"] = DiffYellow;
        colors["DiffAccent"] = DiffYellow;
        // No-cue placeholder: faint diagonal hatch on a neutral base, dim gray italic text.
        colors["NoCueBg"] = light ? "#F6F6F6" : "#262626";
        colors["NoCueHatch"] = light ? "#D4D4D4" : "#3E3E3E";
        // Base color under the hatch; Theme.Apply replaces this with the hatch DrawingBrush.
        colors["NoCueHatchBrush"] = colors["NoCueBg"];
        colors["NoCueFg"] = light ? "#6E6E6E" : "#9A9A9A";
        // Overview ruler beside the scrollbar.
        colors["RulerBg"] = light ? "#F0F0F0" : "#242424";
        colors["RulerGap"] = light ? "#8A8A8A" : "#A0A0A0";
        // Themed check box and keyboard focus ring.
        colors["CheckBoxBg"] = light ? "#FFFFFF" : "#333333";
        colors["CheckBoxBorder"] = light ? "#767676" : "#9A9A9A";
        colors["CheckBoxMark"] = light ? "#1A1A1A" : "#FFFFFF";
        colors["FocusRing"] = colors["LinkFg"];
        colors["UniqueBg"] = DiffGreen;
        colors["ChangedFg"] = colors[light ? "AboutFg" : "AboutFooterRule"];
        colors["UniqueFg"] = colors["ChangedFg"];

        return colors;
    }
}
