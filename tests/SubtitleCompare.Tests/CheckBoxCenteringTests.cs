using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using SubtitleCompare.Core.Ui;
using Xunit.Abstractions;

namespace SubtitleCompare.Tests;

/// <summary>Andy's 1.1.37 report: the About check mark sat low and to the right in its box.</summary>
public class CheckBoxCenteringTests(ITestOutputHelper output)
{
    private static readonly XNamespace P = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Theory]
    [InlineData(1.0, false)]
    [InlineData(1.0, true)]
    [InlineData(1.25, false)]
    [InlineData(1.25, true)]
    [InlineData(1.5, false)]
    [InlineData(1.5, true)]
    [InlineData(1.75, false)]
    [InlineData(1.75, true)]
    [InlineData(2.0, false)]
    [InlineData(2.0, true)]
    [InlineData(2.25, false)]
    [InlineData(2.25, true)]
    [InlineData(2.5, false)]
    [InlineData(2.5, true)]
    [InlineData(3.0, false)]
    [InlineData(3.0, true)]
    [InlineData(3.5, false)]
    [InlineData(3.5, true)]
    [InlineData(4.0, false)]
    [InlineData(4.0, true)]
    public void Checked_mark_is_centered_and_does_not_touch_the_border(double scale, bool light)
    {
        RunSta(() =>
        {
            var app = XDocument.Load(Path.Combine(AppDir(), "App.xaml"));
            var styles = app.Root!.Element(P + "Application.Resources")!.Elements(P + "Style")
                .Where(s => ((string?)s.Attribute("TargetType") == "CheckBox" && s.Attribute(X + "Key") is null)
                            || (string?)s.Attribute(X + "Key") == "ThemedFocusVisual");
            var dictionary = new XElement(P + "ResourceDictionary",
                new XAttribute("xmlns", P.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "x", X.NamespaceName),
                styles.Select(s => new XElement(s)));
            var resources = (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
            var palette = ThemePalette.For(light);
            foreach (var (key, hex) in palette)
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                brush.Freeze();
                resources[key] = brush;
            }

            var checkBox = new CheckBox
            {
                IsChecked = true,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            var root = new Border
            {
                Padding = new Thickness(4),
                Width = 40,
                Height = 32,
                UseLayoutRounding = true,
                Background = (Brush)resources["AboutBg"],
                Resources = resources,
                Child = checkBox
            };

            Layout(root);
            var box = (Border)(checkBox.Template.FindName("CheckBoxBd", checkBox)
                ?? FindBorder(checkBox));
            var checkedPixels = Render(root, scale, out var width, out var height);
            checkBox.IsChecked = false;
            Layout(root);
            var uncheckedPixels = Render(root, scale, out _, out _);

            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = (y * width + x) * 4;
                    var diff = Math.Max(
                        Math.Abs(checkedPixels[i] - uncheckedPixels[i]),
                        Math.Max(
                            Math.Abs(checkedPixels[i + 1] - uncheckedPixels[i + 1]),
                            Math.Abs(checkedPixels[i + 2] - uncheckedPixels[i + 2])));
                    if (diff < 32) continue;
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }
            Assert.True(maxX >= 0, "The checked check box rendered no check mark.");

            var origin = box.TranslatePoint(new Point(0, 0), root);
            var b = box.BorderThickness;
            var left = (origin.X + b.Left) * scale;
            var top = (origin.Y + b.Top) * scale;
            var right = (origin.X + box.ActualWidth - b.Right) * scale;
            var bottom = (origin.Y + box.ActualHeight - b.Bottom) * scale;

            var dx = (minX + maxX + 1) / 2.0 - (left + right) / 2.0;
            var dy = (minY + maxY + 1) / 2.0 - (top + bottom) / 2.0;
            var gapLeft = minX - left;
            var gapTop = minY - top;
            var gapRight = right - (maxX + 1);
            var gapBottom = bottom - (maxY + 1);
            var message = FormattableString.Invariant(
                $"scale={scale}, theme={(light ? "Light" : "Dark")}: check=({minX},{minY})-({maxX + 1},{maxY + 1}), interior=({left:0.##},{top:0.##})-({right:0.##},{bottom:0.##}), offset=({dx:0.##},{dy:0.##}) px, gaps L/T/R/B={gapLeft:0.##}/{gapTop:0.##}/{gapRight:0.##}/{gapBottom:0.##} px");
            output.WriteLine(message);

            Assert.True(Math.Abs(dx) <= 1.0 && Math.Abs(dy) <= 1.0, message);
            Assert.True(gapLeft > 0 && gapTop > 0 && gapRight > 0 && gapBottom > 0, message);
        });
    }

    private static Border FindBorder(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Border border) return border;
        }
        throw new InvalidOperationException("Check box border not found.");
    }

    private static void Layout(FrameworkElement root)
    {
        var size = new Size(root.Width, root.Height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
    }

    private static byte[] Render(FrameworkElement root, double scale, out int width, out int height)
    {
        width = (int)Math.Ceiling(root.Width * scale);
        height = (int)Math.Ceiling(root.Height * scale);
        var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    internal static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    internal static string AppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException();
    }
}
