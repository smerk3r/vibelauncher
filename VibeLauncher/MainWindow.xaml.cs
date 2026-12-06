using System.Diagnostics;
using System.Windows;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;

namespace VibeLauncher;

public partial class MainWindow : Window
{
    private readonly MinecraftPath _minecraftPath = new();
    private readonly CMLauncher _launcher;

    public MainWindow()
    {
        InitializeComponent();
        _launcher = new CMLauncher(_minecraftPath);
        _launcher.ProgressChanged += (_, e) => Dispatcher.Invoke(() =>
            StatusText.Text = $"Загрузка файлов Minecraft: {e.ProgressPercentage}%");
    }

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var version = VersionBox.Text.Trim();

        if (username.Length is < 3 or > 16 || username.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
        {
            MessageBox.Show("Никнейм должен содержать 3–16 символов: латинские буквы, цифры или _.",
                "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(version))
        {
            MessageBox.Show("Укажи версию Minecraft.", "VibeLauncher");
            return;
        }

        PlayButton.IsEnabled = false;
        try
        {
            StatusText.Text = $"Подготовка Minecraft {version}...";
            var versions = await _launcher.GetAllVersionsAsync();
            var selected = versions.FirstOrDefault(v => v.Name.Equals(version, StringComparison.OrdinalIgnoreCase));
            if (selected is null)
            {
                StatusText.Text = "Загрузка выбранной версии...";
                await _launcher.InstallAsync(version);
            }

            var options = new MLaunchOption
            {
                Session = MSession.CreateOfflineSession(username),
                MaximumRamMb = 4096,
                GameLauncherName = "VibeLauncher",
                GameLauncherVersion = "0.1.0"
            };

            StatusText.Text = "Запуск отдельного окна Minecraft...";
            var process = await _launcher.CreateProcessAsync(version, options);
            process.Start();
            StatusText.Text = "Minecraft запущен. Можно свернуть лаунчер.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось запустить игру.";
            MessageBox.Show($"Ошибка запуска: {ex.Message}\n\nПроверь версию и подключение к интернету.",
                "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            PlayButton.IsEnabled = true;
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StatusText.Text = "Проверка списка версий...";
            await _launcher.GetAllVersionsAsync();
            StatusText.Text = "Список версий обновлён.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось обновить список версий.";
            MessageBox.Show(ex.Message, "VibeLauncher");
        }
    }
}
