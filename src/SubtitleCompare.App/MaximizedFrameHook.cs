using System.Windows;
using System.Windows.Interop;

namespace SubtitleCompare.App;

/// <summary>
/// While maximized, DWM draws no window border (<see cref="SubtitleCompare.Core.Ui.MaximizedFrame"/>);
/// when restored the border goes back to the window background. Both go through
/// <see cref="Theme.ApplyCaption"/> so there is one place that sets title bar attributes.
///
/// 1.1.31: no <c>WM_NCCALCSIZE</c> handling. MainWindow uses standard Windows chrome, so the title
/// bar is non-client; 1.1.30 set the client rect from the window rect and the caption vanished.
/// </summary>
internal static class MaximizedFrameHook
{
    private const int WmSize = 0x0005;
    private const int SizeRestored = 0;
    private const int SizeMaximized = 2;

    public static void Attach(Window window)
    {
        if (PresentationSource.FromVisual(window) is not HwndSource src)
            return;

        src.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
        {
            if (msg == WmSize)
            {
                var state = (int)(wParam.ToInt64() & 0xFFFF);
                if (state is SizeMaximized or SizeRestored)
                    Theme.ApplyCaption(window, state == SizeMaximized);
            }

            return IntPtr.Zero;
        });
        Theme.ApplyCaption(window);
    }
}
