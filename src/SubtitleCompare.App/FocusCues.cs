using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace SubtitleCompare.App;

/// <summary>
/// Shows the themed focus ring only for keyboard focus.
/// <para>
/// WPF draws FocusVisualStyle whenever an element has keyboard focus, including when a
/// button is clicked with the mouse and when focus returns to the owner button after a
/// dialog closes (Andy's dotted-outline bug on the About button). This tracks the last
/// input: mouse or touch hides the ring by giving the focused element an empty focus
/// visual; Tab, arrow keys and other keyboard navigation bring the themed ring back.
/// The ring itself is never removed for keyboard users.
/// </para>
/// </summary>
internal static class FocusCues
{
    private static readonly Style Hidden = CreateHidden();
    private static bool _installed;
    private static bool _redrawing;

    /// <summary>True when the last user input was keyboard navigation.</summary>
    public static bool KeyboardMode { get; private set; }

    public static void Install()
    {
        if (_installed)
            return;
        _installed = true;
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => SetMode(false)), true);
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.PreviewTouchDownEvent, new EventHandler<TouchEventArgs>((_, _) => SetMode(false)), true);
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKeyDown), true);
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnGotKeyboardFocus), true);
        EventManager.RegisterClassHandler(typeof(ContentElement), ContentElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnGotKeyboardFocus), true);
    }

    /// <summary>Keys that mean the user is navigating with the keyboard.</summary>
    public static bool IsKeyboardNavigationKey(Key key, ModifierKeys modifiers)
    {
        if (key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
            return true;
        if ((modifiers & ModifierKeys.Alt) != 0)
            return true;
        return key is Key.System;
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsKeyboardNavigationKey(key, Keyboard.Modifiers))
            SetMode(true);
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_redrawing)
            return;
        Apply(e.NewFocus);
    }

    private static void SetMode(bool keyboard)
    {
        KeyboardMode = keyboard;
        Apply(Keyboard.FocusedElement);
    }

    private static void Apply(IInputElement? focused)
    {
        if (focused is not DependencyObject d)
            return;

        // WPF draws the focus visual before this handler runs, and changing
        // FocusVisualStyle does not redraw one that is already showing, so remove it first.
        if (d is UIElement ui)
            RemoveFocusVisual(ui);

        switch (focused)
        {
            case Control c:
                if (KeyboardMode)
                    c.ClearValue(Control.FocusVisualStyleProperty);
                else
                    c.FocusVisualStyle = Hidden;
                break;
            case FrameworkContentElement f:
                if (KeyboardMode)
                    f.ClearValue(FrameworkContentElement.FocusVisualStyleProperty);
                else
                    f.FocusVisualStyle = Hidden;
                break;
        }

        if (KeyboardMode && focused.IsKeyboardFocused && d is UIElement target && !HasFocusVisual(target))
        {
            // Ask WPF to draw the themed focus visual again by moving keyboard focus away and back.
            _redrawing = true;
            try
            {
                Keyboard.ClearFocus();
                target.Focus();
            }
            finally
            {
                _redrawing = false;
            }
        }
    }

    private static bool HasFocusVisual(UIElement ui)
    {
        var list = AdornerLayer.GetAdornerLayer(ui)?.GetAdorners(ui);
        return list is not null && list.Any(a => a.GetType().Name == "FocusVisualAdorner");
    }

    private static void RemoveFocusVisual(UIElement ui)
    {
        var layer = AdornerLayer.GetAdornerLayer(ui);
        var list = layer?.GetAdorners(ui);
        if (layer is null || list is null)
            return;
        foreach (var a in list)
        {
            if (a.GetType().Name == "FocusVisualAdorner")
                layer.Remove(a);
        }
    }

    private static Style CreateHidden()
    {
        var s = new Style();
        s.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate()));
        s.Seal();
        return s;
    }
}
