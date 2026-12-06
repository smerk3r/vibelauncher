using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;

namespace VibeLauncher.Uninstaller;

public partial class MainWindow : Window
{
    private readonly string _installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    private readonly string _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VibeLauncher");
    private bool _busy;

    public MainWindow() => InitializeComponent();

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var answer = MessageBox.Show(
            "Ты действительно хочешь удалить VibeLauncher?\n\n" +
            "Minecraft, игровые миры и папка .minecraft не будут удалены.",
            "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
        {
            ShowThanks();
            return;
        }

        _busy = true;
        RemoveButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        KeepData.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Heading.Text = "Удаляем VibeLauncher…";
        Description.Text = "Пожалуйста, подожди. Не закрывай это окно.";
        string[] stages = ["Подготовка к удалению…", "Удаление ярлыков…", "Удаление компонентов…", "Завершение…"];
        for (int i = 0; i < stages.Length; i++)
        {
            ProgressText.Text = stages[i];
            var animation = new DoubleAnimation((i + 1) * 25, TimeSpan.FromMilliseconds(550));
            Progress.BeginAnimation(System.Windows.Controls.ProgressBar.ValueProperty, animation);
            await Task.Delay(580);
        }

        try
        {
            RemoveShortcuts();
            if (!KeepData.IsChecked.GetValueOrDefault() && Directory.Exists(_dataDir))
                Directory.Delete(_dataDir, true);

            var root = Path.GetPathRoot(_installDir);
            if (string.IsNullOrWhiteSpace(root) || string.Equals(_installDir, root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Путь установки выглядит небезопасно; удаление остановлено.");

            // The running executable cannot delete itself. A detached cleanup command removes the
            // installation directory after this window exits.
            var script = "$p='" + _installDir.Replace("'", "''") + "'; Start-Sleep -Seconds 2; " +
                         "if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue }";
            var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -EncodedCommand " + encoded)
            { UseShellExecute = false, CreateNoWindow = true });
            Heading.Text = "Спасибо, что попробовали VibeLauncher!";
            Description.Text = "Извините, если наш лаунчер вам не понравился 😢";
            ProgressText.Text = "Удаление завершено.";
            await Task.Delay(1800);
            Close();
        }
        catch (Exception ex)
        {
            Heading.Text = "Не удалось завершить удаление";
            Description.Text = ex.Message;
            ProgressText.Text = "Проверь права доступа и попробуй ещё раз.";
            CancelButton.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => ShowThanks();

    private async void ShowThanks()
    {
        Heading.Text = "Спасибо, что не удалили наш лаунчер!";
        Description.Text = "Рады, что VibeLauncher остаётся с тобой 💜";
        Subtitle.Text = "Удаление отменено";
        KeepData.Visibility = Visibility.Collapsed;
        RemoveButton.Visibility = Visibility.Collapsed;
        CancelButton.Content = "Закрыть";
        CancelButton.Click -= Cancel_Click;
        CancelButton.Click += (_, _) => Close();
        await Task.Delay(1200);
    }

    private static void RemoveShortcuts()
    {
        string[] locations =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
        ];
        foreach (var location in locations)
        {
            if (!Directory.Exists(location)) continue;
            foreach (var shortcut in Directory.EnumerateFiles(location, "VibeLauncher.lnk", SearchOption.AllDirectories))
            {
                try { File.Delete(shortcut); } catch { }
            }
        }
    }
}
