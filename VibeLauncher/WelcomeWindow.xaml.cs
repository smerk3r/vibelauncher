using System.IO;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace VibeLauncher;

public partial class WelcomeWindow : Window
{
    private int _step;
    public string SelectedGameFolder { get; private set; } = "";

    public WelcomeWindow()
    {
        InitializeComponent();
        FolderBox.Text = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
    }

    private void OpenTelegram_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://t.me/vibecoderbaza") { UseShellExecute = true });
    }

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            _step = 1;
            StepTelegram.Visibility = Visibility.Collapsed;
            StepFolder.Visibility = Visibility.Visible;
            ContinueButton.Content = "Завершить настройку  ✓";
            return;
        }

        var folder = FolderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            MessageBox.Show("Укажи папку для Minecraft.", "VibeLauncher");
            return;
        }

        try
        {
            Directory.CreateDirectory(folder);
            SelectedGameFolder = folder;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось создать папку: " + ex.Message, "VibeLauncher");
        }
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Папка Minecraft", InitialDirectory = Directory.Exists(FolderBox.Text) ? FolderBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
        if (dialog.ShowDialog(this) == true) FolderBox.Text = dialog.FolderName;
    }
}