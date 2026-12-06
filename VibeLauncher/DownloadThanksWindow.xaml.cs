using System.Windows;
using System.Windows.Media.Animation;

namespace VibeLauncher;

public partial class DownloadThanksWindow : Window
{
    public DownloadThanksWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(450))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });

            // Keep the thank-you screen visible for five seconds, then fade it away smoothly.
            await Task.Delay(TimeSpan.FromSeconds(5));
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(650))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (_, _) => Close();
            BeginAnimation(OpacityProperty, fadeOut);
        };
    }
}