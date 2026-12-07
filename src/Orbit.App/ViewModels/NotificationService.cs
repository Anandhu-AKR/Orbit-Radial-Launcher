using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Orbit.Core.Interfaces;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;

namespace Orbit.App.ViewModels;

public class NotificationService : INotificationService
{
    private static readonly Regex PercentRegex = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);
    private static Window? _activeWindow;
    private static DispatcherTimer? _activeTimer;

    public void ShowSuccess(string message, string? title = null) =>
        ShowToast(message, title ?? "Done", "#10B981", "\uE73E");

    public void ShowError(string message, string? title = null) =>
        ShowToast(message, title ?? "Error", "#EF4444", "\uEA39");

    public void ShowInfo(string message, string? title = null) =>
        ShowToast(message, title ?? "Orbit", "#6366F1", "\uE946");

    private static void ShowToast(string message, string title, string colorHex, string defaultGlyph)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            var baseColor = (Color)ColorConverter.ConvertFromString(colorHex);
            var font = Application.Current?.TryFindResource("DefaultFont") as FontFamily
                ?? new FontFamily(new Uri("pack://application:,,,/Orbit.App;component/Fonts/"), "./#Satoshi, Segoe UI");
            var iconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

            double? levelPercent = null;
            var match = PercentRegex.Match(message);
            if (match.Success && double.TryParse(match.Groups[1].Value, out var parsed))
                levelPercent = Math.Clamp(parsed, 0, 100);

            bool isMuted = message.Contains("Muted", StringComparison.OrdinalIgnoreCase);
            bool isMic = title.Contains("Micro", StringComparison.OrdinalIgnoreCase) ||
                         message.Contains("Mic", StringComparison.OrdinalIgnoreCase);
            bool isBrightness = title.Contains("Bright", StringComparison.OrdinalIgnoreCase);
            bool isVolume = !isMic && !isBrightness &&
                            (title.Contains("Volume", StringComparison.OrdinalIgnoreCase) ||
                             title.Contains("Audio", StringComparison.OrdinalIgnoreCase));

            var iconGlyph = defaultGlyph;
            if (isMuted) iconGlyph = isMic ? "\uEC54" : "\uE74F";
            else if (isMic) iconGlyph = "\uE720";
            else if (isBrightness) iconGlyph = "\uE706";
            else if (isVolume && levelPercent is { } vol)
                iconGlyph = vol == 0 ? "\uE74F" : vol < 33 ? "\uE992" : vol < 66 ? "\uE993" : "\uE995";

            var accentColor = isMuted ? Color.FromRgb(148, 163, 184)
                : levelPercent is { } lvl ? InterpolateLevelColor(lvl / 100.0)
                : baseColor;

            // Left circular glowing orb
            var orb = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(20),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, accentColor.R, accentColor.G, accentColor.B)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new RadialGradientBrush(
                    Color.FromArgb(72, accentColor.R, accentColor.G, accentColor.B),
                    Color.FromArgb(18, accentColor.R, accentColor.G, accentColor.B)),
                Child = new TextBlock
                {
                    Text = iconGlyph,
                    FontFamily = iconFont,
                    FontSize = 17,
                    Foreground = new SolidColorBrush(accentColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            // Center text & optional segmented meter
            var centerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            centerStack.Children.Add(new TextBlock
            {
                Text = title.ToUpperInvariant(),
                Foreground = new SolidColorBrush(Color.FromArgb(215, accentColor.R, accentColor.G, accentColor.B)),
                FontWeight = FontWeights.SemiBold,
                FontSize = 10,
                FontFamily = font,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            if (levelPercent is { } pct)
            {
                const int segments = 12;
                int litCount = pct <= 0 ? 0 : (int)Math.Ceiling(pct / (100.0 / segments));
                var meter = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 6, 0, 2)
                };
                for (int i = 0; i < segments; i++)
                {
                    var segColor = isMuted
                        ? Color.FromRgb(100, 116, 139)
                        : InterpolateLevelColor(i / (double)(segments - 1));
                    bool lit = i < litCount;
                    meter.Children.Add(new Border
                    {
                        Width = 12,
                        Height = lit ? 10 : 7,
                        CornerRadius = new CornerRadius(3),
                        Margin = new Thickness(0, 0, i == segments - 1 ? 0 : 4, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Background = new SolidColorBrush(lit
                            ? segColor
                            : Color.FromArgb(95, 51, 65, 85))
                    });
                }
                centerStack.Children.Add(meter);
            }
            else
            {
                centerStack.Children.Add(new TextBlock
                {
                    Text = message,
                    Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                    FontSize = 13.5,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(0, 2, 0, 0),
                    FontFamily = font,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(orb, 0);
            Grid.SetColumn(centerStack, 1);
            layout.Children.Add(orb);
            layout.Children.Add(centerStack);

            if (levelPercent is { } readoutPct)
            {
                var badgeText = new TextBlock
                {
                    Text = isMuted ? "MUTED" : $"{Math.Round(readoutPct)}%",
                    Foreground = new SolidColorBrush(isMuted ? Color.FromRgb(148, 163, 184) : Color.FromRgb(248, 250, 252)),
                    FontFamily = font,
                    FontSize = isMuted ? 11 : 19,
                    FontWeight = isMuted ? FontWeights.SemiBold : FontWeights.Light,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(14, 0, 2, 0)
                };
                Grid.SetColumn(badgeText, 2);
                layout.Children.Add(badgeText);
            }

            var capsule = new Border
            {
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(24),
                Padding = new Thickness(14, 11, 18, 11),
                BorderThickness = new Thickness(1),
                BorderBrush = new LinearGradientBrush(
                    Color.FromArgb(165, 226, 232, 240),
                    Color.FromArgb(120, accentColor.R, accentColor.G, accentColor.B),
                    new Point(0, 0), new Point(1, 1)),
                Background = new LinearGradientBrush(
                    Color.FromArgb(240, 22, 31, 44),
                    Color.FromArgb(245, 11, 16, 24),
                    new Point(0, 0), new Point(1, 1)),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 3,
                    Opacity = 0.55,
                    Color = Colors.Black
                },
                Child = layout
            };

            var slide = new TranslateTransform(0, 0);
            capsule.RenderTransform = slide;

            var work = SystemParameters.WorkArea;
            var toastWidth = levelPercent.HasValue ? 356.0 : 332.0;
            var toastHeight = 88.0;
            var left = work.Left + (work.Width - toastWidth) / 2;
            var top = work.Bottom - toastHeight - 18;

            if (_activeWindow is { IsVisible: true } existing)
            {
                _activeTimer?.Stop();
                existing.BeginAnimation(UIElement.OpacityProperty, null);
                existing.Opacity = 1;
                existing.Width = toastWidth;
                existing.Height = toastHeight;
                existing.Left = left;
                existing.Top = top;
                existing.Content = capsule;
                StartDismissTimer(existing);
                return;
            }

            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                IsHitTestVisible = false,
                Width = toastWidth,
                Height = toastHeight,
                Left = left,
                Top = top,
                Opacity = 0,
                Content = capsule
            };
            _activeWindow = window;
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activeWindow, window)) _activeWindow = null;
                _activeTimer?.Stop();
            };
            window.Show();
            window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            slide.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(170))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            StartDismissTimer(window);
        });
    }

    private static Color InterpolateLevelColor(double t)
    {
        Color c0, c1;
        double local;
        if (t < 0.45)
        {
            c0 = Color.FromRgb(34, 197, 94);
            c1 = Color.FromRgb(234, 179, 8);
            local = t / 0.45;
        }
        else if (t < 0.75)
        {
            c0 = Color.FromRgb(234, 179, 8);
            c1 = Color.FromRgb(249, 115, 22);
            local = (t - 0.45) / 0.30;
        }
        else
        {
            c0 = Color.FromRgb(249, 115, 22);
            c1 = Color.FromRgb(239, 68, 68);
            local = (t - 0.75) / 0.25;
        }
        byte Lerp(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(local, 0, 1));
        return Color.FromRgb(Lerp(c0.R, c1.R), Lerp(c0.G, c1.G), Lerp(c0.B, c1.B));
    }

    private static void StartDismissTimer(Window window)
    {
        _activeTimer?.Stop();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
        _activeTimer = timer;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(240));
            fadeOut.Completed += (_, _) =>
            {
                if (window.IsVisible) window.Close();
            };
            window.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        };
        timer.Start();
    }
}
