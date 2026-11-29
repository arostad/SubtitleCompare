using System.Globalization;

namespace SubtitleCompare.Core.Ui;

/// <summary>
/// DWM title bar attributes and colors. Every window sets its caption, border, and caption text
/// to the app's own theme colors so the Windows "Show accent color on title bars" setting never
/// changes how the app looks. Light mode sets real colors too, never <c>DWMWA_COLOR_DEFAULT</c>,
/// because the default lets the accent through. Attributes 34-36 need Windows 11 (build 22000);
/// Windows 10 returns an error HRESULT, which callers ignore.
/// </summary>
public static class DwmCaption
{
    /// <summary><c>DWMWA_USE_IMMERSIVE_DARK_MODE</c>.</summary>
    public const int UseImmersiveDarkMode = 20;

    /// <summary>Pre-20H1 id for immersive dark mode, used when 20 fails.</summary>
    public const int UseImmersiveDarkModeLegacy = 19;

    /// <summary><c>DWMWA_BORDER_COLOR</c>.</summary>
    public const int BorderColor = 34;

    /// <summary><c>DWMWA_CAPTION_COLOR</c>.</summary>
    public const int CaptionColor = 35;

    /// <summary><c>DWMWA_TEXT_COLOR</c>.</summary>
    public const int TextColor = 36;

    /// <summary>Theme key for the caption text color.</summary>
    public const string TextKey = "CaptionFg";

    /// <summary>COLORREF (0x00BBGGRR) for an RGB color.</summary>
    public static uint ColorRef(byte r, byte g, byte b) => (uint)(r | (g << 8) | (b << 16));

    /// <summary>COLORREF for <c>#RRGGBB</c> or <c>#AARRGGBB</c>; alpha is dropped.</summary>
    public static uint ColorRef(string hex)
    {
        var s = hex.Trim().TrimStart('#');
        if (s.Length == 8)
            s = s[2..];
        if (s.Length != 6)
            throw new FormatException($"Expected #RRGGBB or #AARRGGBB, got '{hex}'.");

        var rgb = uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ColorRef((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    /// <summary>Caption text color for the theme.</summary>
    public static string TextHex(bool light) => ThemePalette.For(light)[TextKey];

    /// <summary>
    /// Border color: <see cref="MaximizedFrame.BorderColorNone"/> while maximized, otherwise the
    /// window's own background, so DWM never falls back to the accent border.
    /// </summary>
    public static uint Border(bool maximized, uint background) =>
        MaximizedFrame.BorderColor(maximized, background);
}