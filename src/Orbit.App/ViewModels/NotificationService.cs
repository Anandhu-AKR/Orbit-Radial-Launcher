using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Orbit.Core.Interfaces;

namespace Orbit.App.ViewModels;

public class NotificationService : INotificationService
{
    public void ShowSuccess(string message, string? title = null)
    {
        ShowToast(message, title ?? "Success", "#10B981");
    }

    public void ShowError(string message, string? title = null)
    {
        ShowToast(message, title ?? "Error", "#EF4444");
    }

    public void ShowInfo(string message, string? title = null)
    {
        ShowToast(message, title ?? "Orbit", "#6366F1");
    }

    private static void ShowToast(string message, string title, string colorHex)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            var color = (Color)ColorConverter.ConvertFromString(colorHex);
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                Width = 320,
                Height = 80,
                Left = SystemParameters.PrimaryScreenWidth - 340,
                Top = 20,
                Content = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                    BorderBrush = new SolidColorBrush(color),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16, 12, 16, 12),
                    Child = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = title, Foreground = new SolidColorBrush(color),
                                FontWeight = FontWeights.Medium, FontSize = 13,
                                FontFamily = Application.Current?.TryFindResource("DefaultFont") as FontFamily ?? new FontFamily(new Uri("pack://application:,,,/Orbit.App;component/Fonts/"), "./#Satoshi, Segoe UI") },
                            new TextBlock { Text = message, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                                FontSize = 12, Margin = new Thickness(0, 2, 0, 0),
                                FontFamily = Application.Current?.TryFindResource("DefaultFont") as FontFamily ?? new FontFamily(new Uri("pack://application:,,,/Orbit.App;component/Fonts/"), "./#Satoshi, Segoe UI"),
                                TextTrimming = TextTrimming.CharacterEllipsis }
                        }
                    }
                }
            };

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                fadeOut.Completed += (_, _) => { if (window.IsVisible) window.Close(); };
                window.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            };
            window.Closed += (_, _) => timer.Stop();
            window.Show();
            timer.Start();
        });
    }
}
