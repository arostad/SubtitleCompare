using ThemeMode = SubtitleCompare.Core.Ui.ThemeMode;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using SubtitleCompare.Core.Diagnostics;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.App;

/// <summary>
/// Defaults to Dark and supports Dark / Light / Auto persisted in
/// <c>%LOCALAPPDATA%\SubtitleCompare\theme.txt</c>. Auto follows Windows
/// AppsUseLightTheme; Dark and Light hold regardless of the OS setting.
/// Keeps brushes and every window's DWM title bar in sync.
/// </summary>
internal static class Theme
{
    public static bool IsAppsLight { get; private set; } = false;

    public static ThemeMode Mode { get; private set; } = ThemeMode.Dark;

    public static event EventHandler? Changed;

    public static void Initialize()
    {
        Mode = ThemePreference.LoadMode();
        Apply(ThemePreference.Resolve(Mode, ReadAppsUseLightTheme()));
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public static void Shutdown()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    public static void Cycle() => SetMode(ThemePreference.Cycle(Mode));

    public static void SetMode(ThemeMode mode)
    {
        Mode = mode;
        ThemePreference.SaveMode(mode);
        Apply(ThemePreference.Resolve(mode, ReadAppsUseLightTheme()));
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
            return;

        var light = ReadAppsUseLightTheme();
        var app = Application.Current;
        if (app is null)
            return;

        app.Dispatcher.Invoke(() =>
        {
            if (Mode != ThemeMode.Auto || light == IsAppsLight)
            {
                // Accent or title bar settings may have changed; keep our caption colors.
                ApplyCaptionToAll();
                return;
            }

            Apply(light);
            Changed?.Invoke(null, EventArgs.Empty);
        });
    }

    public static bool ReadAppsUseLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int i)
                return i != 0;
        }
        catch
        {
            // fall through to dark
        }

        return false;
    }

    public static void Apply(bool light)
    {
        IsAppsLight = light;
        var r = Application.Current.Resources;
        foreach (var (key, hex) in ThemePalette.For(light))
            r[key] = Frozen(hex);
        OverrideSystem(r, light);
        ApplyCaptionToAll();
    }

    private static void ApplyCaptionToAll()
    {
        if (Application.Current is not { } app)
            return;
        foreach (Window window in app.Windows)
            ApplyCaption(window);
    }

    private static void OverrideSystem(ResourceDictionary r, bool light)
    {
        r[SystemColors.WindowBrushKey] = Frozen(light ? "#FFFFFF" : "#2C2F36");
        r[SystemColors.WindowTextBrushKey] = Frozen(light ? "#1A1A1A" : "#E8EAED");
        r[SystemColors.ControlBrushKey] = Frozen(light ? "#FFFFFF" : "#2C2F36");
        r[SystemColors.ControlTextBrushKey] = Frozen(light ? "#1A1A1A" : "#E8EAED");
        r[SystemColors.ControlLightBrushKey] = Frozen(light ? "#F4F5F7" : "#3A3D45");
        r[SystemColors.ControlDarkBrushKey] = Frozen(light ? "#C5CAD3" : "#181A1E");
        r[SystemColors.GrayTextBrushKey] = Frozen(light ? "#5C6570" : "#A8B0BA");
        r[SystemColors.HighlightBrushKey] = Frozen(light ? "#BBDEFB" : "#1E3A5F");
        r[SystemColors.HighlightTextBrushKey] = Frozen(light ? "#1A1A1A" : "#E8EAED");
        r[SystemColors.InactiveSelectionHighlightBrushKey] = Frozen(light ? "#E3F2FD" : "#243044");
        r[SystemColors.InactiveSelectionHighlightTextBrushKey] = Frozen(light ? "#1A1A1A" : "#E8EAED");
    }

    public static Brush Get(string key) =>
        Application.Current.TryFindResource(key) as Brush ?? Brushes.Transparent;

    /// <summary>
    /// Call from SourceInitialized. Colors the title bar now and again whenever the window's
    /// background changes (a theme switch updates it through DynamicResource).
    /// </summary>
    public static void AttachCaption(Window window)
    {
        ApplyCaption(window);
        var descriptor = DependencyPropertyDescriptor.FromProperty(Control.BackgroundProperty, typeof(Window));
        EventHandler onBackground = (_, _) => ApplyCaption(window);
        descriptor.AddValueChanged(window, onBackground);
        window.Closed += (_, _) => descriptor.RemoveValueChanged(window, onBackground);
    }

    /// <summary>
    /// Sets immersive dark mode and the caption, border, and caption text colors from the
    /// window's own background and the theme foreground. Never leaves them at the DWM default,
    /// so "Show accent color on title bars" can't recolor the app.
    /// </summary>
    public static void ApplyCaption(Window window, bool? maximized = null)
    {
        if (PresentationSource.FromVisual(window) is not HwndSource src)
            return;

        var back = window.Background is SolidColorBrush brush
            ? DwmCaption.ColorRef(brush.Color.R, brush.Color.G, brush.Color.B)
            : DwmCaption.ColorRef(ThemePalette.For(IsAppsLight)["AppBg"]);
        var text = DwmCaption.ColorRef(DwmCaption.TextHex(IsAppsLight));
        var isMaximized = maximized ?? window.WindowState == WindowState.Maximized;

        try
        {
            var hwnd = src.Handle;
            var dark = IsAppsLight ? 0u : 1u;
            if (Set(hwnd, DwmCaption.UseImmersiveDarkMode, dark) != 0)
                Set(hwnd, DwmCaption.UseImmersiveDarkModeLegacy, dark);
            // Windows 10 returns an error HRESULT for 34-36; ignored.
            Set(hwnd, DwmCaption.CaptionColor, back);
            Set(hwnd, DwmCaption.BorderColor, DwmCaption.Border(isMaximized, back));
            Set(hwnd, DwmCaption.TextColor, text);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            DebugLog.Error("title bar colors", ex);
        }
    }

    private static int Set(IntPtr hwnd, int attribute, uint value) =>
        DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(uint));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint value, int size);

    private static SolidColorBrush Frozen(string hex)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex)!;
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
