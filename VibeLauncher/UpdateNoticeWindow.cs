using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VibeLauncher;

public sealed class UpdateNoticeWindow : Window
{
    private readonly string _releaseUrl;

    public UpdateNoticeWindow(string version, string notes, string releaseUrl)
    {
        _releaseUrl = releaseUrl;
        Title = "Обновление VibeLauncher";
        Width = 520;
        Height = 390;
        MinWidth = 480;
        MinHeight = 350;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromRgb(18, 14, 29));
        Foreground = Brushes.White;
        ShowInTaskbar = false;
        Opacity = 0;

        var card = new Border
        {
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(30),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 65, 139)),
            Background = new LinearGradientBrush(
                Color.FromRgb(48, 29, 75), Color.FromRgb(22, 17, 36), 35)
        };
        var layout = new StackPanel();
        card.Child = layout;

        layout.Children.Add(new TextBlock
        {
            Text = "VIBE LAUNCHER  •  UPDATE",
            Foreground = new SolidColorBrush(Color.FromRgb(207, 174, 255)),
            FontSize = 11,
            FontWeight = FontWeights.Bold
        });
        layout.Children.Add(new TextBlock
        {
            Text = "Доступно обновление!",
            FontSize = 28,
            FontWeight = FontWeights.ExtraBold,
            Margin = new Thickness(0, 12, 0, 4)
        });
        layout.Children.Add(new TextBlock
        {
            Text = $"Новая версия {version} уже опубликована на GitHub.",
            Foreground = new SolidColorBrush(Color.FromRgb(210, 199, 225)),
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 15)
        });
        layout.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(notes) ? "Открой страницу релиза, чтобы посмотреть изменения и скачать установщик." : notes.Trim(),
            Foreground = new SolidColorBrush(Color.FromRgb(183, 170, 203)),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 95,
            Margin = new Thickness(0, 0, 0, 22)
        });

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
        buttons.Children.Add(MakeButton("GitHub · Скачать", Color.FromRgb(153, 111, 226), () => Open(_releaseUrl)));
        buttons.Children.Add(MakeButton("Наш Telegram", Color.FromRgb(72, 53, 105), () => Open("https://t.me/vibeGXbaza")));
        buttons.Children.Add(MakeButton("Позже", Color.FromRgb(48, 41, 61), Close));
        layout.Children.Add(buttons);

        Content = card;
        Loaded += (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        };
    }

    private static Button MakeButton(string label, Color color, Action action)
    {
        var button = new Button
        {
            Content = label,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(color),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(15, 11, 15, 11),
            Margin = new Thickness(0, 0, 9, 9),
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static void Open(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
