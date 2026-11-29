namespace SubtitleCompare.Core.Ui;

/// <summary>
/// DWM border color for a window: none while maximized (Windows 11; ignored earlier), the
/// caller's restored color otherwise. <see cref="DwmCaption"/> passes the window background so the
/// border never shows the Windows accent color.
///
/// 1.1.30 also handled <c>WM_NCCALCSIZE</c> to clip the client area to the work area (IXSmon 0.1.20's
/// approach). IXSmon draws its own title bar; SubtitleCompare uses standard chrome, so that made the
/// client area cover the caption and the title bar disappeared. 1.1.31 dropped it. With standard
/// chrome, never set the client rect from the window rect.
/// </summary>
public static class MaximizedFrame
{
    /// <summary><c>DWMWA_BORDER_COLOR</c> attribute id.</summary>
    public const int DwmwaBorderColor = DwmCaption.BorderColor;

    /// <summary><c>DWMWA_COLOR_NONE</c>: DWM draws no window border.</summary>
    public const uint BorderColorNone = 0xFFFFFFFE;

    /// <summary>The <c>DWMWA_BORDER_COLOR</c> value for the window's state.</summary>
    public static uint BorderColor(bool maximized, uint restoredColor) =>
        maximized ? BorderColorNone : restoredColor;
}