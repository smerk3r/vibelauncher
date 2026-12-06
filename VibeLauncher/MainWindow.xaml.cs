using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using Microsoft.Win32;

namespace VibeLauncher;

public partial class MainWindow : Window
{
    private readonly MinecraftPath _minecraftPath;
    private readonly MinecraftLauncher _launcher;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };
    private readonly string _dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VibeLauncher");
    private readonly string _profilesFile;
    private List<OfflineProfile> _profiles = [];
    private List<ModrinthProject> _foundMods = [];
    private List<string> _allVersionIds = [];
    private bool _isNavigating;

    public MainWindow()
    {
        InitializeComponent();
        var firstRunFile = Path.Combine(_dataRoot, "first-run.json");
        if (!File.Exists(firstRunFile))
        {
            var thanks = new DownloadThanksWindow();
            thanks.ShowDialog();
        }
        var gameFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        if (!File.Exists(firstRunFile))
        {
            var wizard = new WelcomeWindow();
            if (wizard.ShowDialog() == true)
            {
                gameFolder = wizard.SelectedGameFolder;
                File.WriteAllText(firstRunFile, JsonSerializer.Serialize(new { GameFolder = gameFolder, Completed = true }));
            }
        }
        else
        {
            try
            {
                using var settings = JsonDocument.Parse(File.ReadAllText(firstRunFile));
                if (settings.RootElement.TryGetProperty("GameFolder", out var savedFolder))
                    gameFolder = savedFolder.GetString() ?? gameFolder;
            }
            catch { }
        }
        _minecraftPath = new MinecraftPath(gameFolder);
        _launcher = new MinecraftLauncher(_minecraftPath);
        _profilesFile = Path.Combine(_dataRoot, "profiles.json");
        CreateDesktopShortcut();
        Directory.CreateDirectory(_dataRoot);
        LoadProfiles();
        if (_profiles.Count == 0) { _profiles.Add(new OfflineProfile { Name = "Player" }); SaveProfiles(); }
        AccountsList.ItemsSource = _profiles;
        AccountsList.SelectedIndex = 0;
        UsernameBox.Text = _profiles[0].Name;
        AccountNameBox.Text = "Player";
        ModLoaderBox.SelectedIndex = 0;
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("VibeLauncher/0.2 (https://github.com/smerk3r/vibelauncher)");
    }


    private void CreateDesktopShortcut()
    {
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var shortcut = Path.Combine(desktop, "VibeLauncher.lnk");
            if (File.Exists(shortcut)) return;
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe)) return;
            static string Ps(string value) => value.Replace("'", "''");
            var command = "$w=New-Object -ComObject WScript.Shell;$s=$w.CreateShortcut('" + Ps(shortcut) + "');$s.TargetPath='" + Ps(exe) + "';$s.WorkingDirectory='" + Ps(Path.GetDirectoryName(exe)!) + "';$s.IconLocation='" + Ps(exe) + ",0';$s.Description='VibeLauncher - Minecraft Java';$s.Save()";
            var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));
            Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded)
            { UseShellExecute = false, CreateNoWindow = true });
        }
        catch { }
    }

    private void Navigate(int index, string title, string subtitle)
    {
        if (_isNavigating || MainTabs.SelectedIndex == index) return;
        _isNavigating = true;
        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) =>
        {
            MainTabs.SelectedIndex = index;
            PageTitle.Text = title;
            PageSubtitle.Text = subtitle;
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            fadeIn.Completed += (_, _) => _isNavigating = false;
            MainTabs.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        };
        MainTabs.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }
    private void HomeNav_Click(object s, RoutedEventArgs e) => Navigate(0, "Добро пожаловать!", "Твой Minecraft начинается здесь.");
    private void AccountsNav_Click(object s, RoutedEventArgs e) => Navigate(1, "Аккаунты", "Управление локальными игровыми профилями.");
    private void ModsNav_Click(object s, RoutedEventArgs e) => Navigate(2, "Моды", "Каталог проектов Modrinth.");
    private void PacksNav_Click(object s, RoutedEventArgs e) => Navigate(3, "Сборки", "Импортируй Modrinth modpack в отдельный экземпляр.");
    private void SkinsNav_Click(object s, RoutedEventArgs e) => Navigate(4, "Скины", "Локальные PNG-скины и предпросмотр.");
    private void SettingsNav_Click(object s, RoutedEventArgs e) => Navigate(5, "Настройки", "Параметры VibeLauncher.");
    private void HelpNav_Click(object s, RoutedEventArgs e) => Navigate(6, "Помочь нам", "Поддержи VibeLauncher подпиской на наш Telegram-канал.");
    private void HelpTelegram_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://t.me/vibecoderbaza") { UseShellExecute = true });
    }

    private void LoadProfiles()
    {
        try { if (File.Exists(_profilesFile)) _profiles = JsonSerializer.Deserialize<List<OfflineProfile>>(File.ReadAllText(_profilesFile)) ?? []; }
        catch { _profiles = []; }
    }
    private void SaveProfiles()
    {
        Directory.CreateDirectory(_dataRoot);
        File.WriteAllText(_profilesFile, JsonSerializer.Serialize(_profiles, new JsonSerializerOptions { WriteIndented = true }));
    }
    private void AddAccount_Click(object sender, RoutedEventArgs e)
    {
        var name = AccountNameBox.Text.Trim();
        if (!ValidName(name)) { MessageBox.Show("Ник должен содержать 3–16 символов: латинские буквы, цифры или _.", "VibeLauncher"); return; }
        if (_profiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("Такой профиль уже существует.", "VibeLauncher"); return; }
        _profiles.Add(new OfflineProfile { Name = name });
        SaveProfiles();
        AccountsList.Items.Refresh();
        AccountsList.SelectedIndex = _profiles.Count - 1;
    }
    private void AccountsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AccountsList.SelectedItem is OfflineProfile profile)
        {
            UsernameBox.Text = profile.Name;
            ProfileLabel.Text = "●  " + profile.Name;
        }
    }
    private static bool ValidName(string name) => name.Length is >= 3 and <= 16 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        try
        {
            StatusText.Text = "Получение списка версий...";
            var versions = await _launcher.GetAllVersionsAsync();
            _allVersionIds = versions.Select(v => v.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
            ApplyVersionFilter();
            StatusText.Text = $"Список версий обновлён: {_allVersionIds.Count} доступно.";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось обновить версии."; MessageBox.Show(ex.Message, "VibeLauncher"); }
        finally { RefreshButton.IsEnabled = true; }
    }


    private void VersionFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VersionBox != null) ApplyVersionFilter();
    }

    private void ApplyVersionFilter()
    {
        var selected = VersionBox.Text;
        var filter = (VersionFilterBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Все версии";
        IEnumerable<string> filtered = _allVersionIds;
        if (filter == "Релизы") filtered = filtered.Where(IsReleaseVersion);
        else if (filter == "Снапшоты") filtered = filtered.Where(IsSnapshotVersion);
        var items = filtered.ToList();
        VersionBox.ItemsSource = items;
        if (items.Contains(selected)) VersionBox.SelectedItem = selected;
        else if (items.Count > 0) VersionBox.SelectedIndex = 0;
    }

    private static bool IsSnapshotVersion(string name) =>
        name.Contains('w') || name.Contains("-pre", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("-rc", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("experimental", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("combat", StringComparison.OrdinalIgnoreCase);

    private static bool IsReleaseVersion(string name) =>
        !IsSnapshotVersion(name) && name.Length > 0 && char.IsDigit(name[0]);

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var version = VersionBox.Text.Trim();
        if (!ValidName(username)) { MessageBox.Show("Никнейм должен содержать 3–16 символов: латинские буквы, цифры или _.", "VibeLauncher"); return; }
        if (string.IsNullOrWhiteSpace(version)) { MessageBox.Show("Выбери версию Minecraft.", "VibeLauncher"); return; }
        PlayButton.IsEnabled = false;
        try
        {
            StatusText.Text = $"Проверка и загрузка Minecraft {version}...";
            await _launcher.InstallAsync(version);
            var options = new MLaunchOption { Session = MSession.CreateOfflineSession(username), MaximumRamMb = 4096, GameLauncherName = "VibeLauncher", GameLauncherVersion = "0.2.0" };
            StatusText.Text = "Запуск отдельного окна Minecraft...";
            var process = await _launcher.BuildProcessAsync(version, options);
            process.Start();
            StatusText.Text = "Minecraft запущен.";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось запустить игру."; MessageBox.Show($"Ошибка запуска: {ex.Message}\nПроверь версию и подключение к интернету.", "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { PlayButton.IsEnabled = true; }
    }

    private async void SearchMods_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ModSearchBox.Text)) { ModsStatus.Text = "Введи название мода."; return; }
        SearchModsButtonState(false);
        try
        {
            ModsStatus.Text = "Ищем моды на Modrinth...";
            var url = "https://api.modrinth.com/v2/search?query=" + Uri.EscapeDataString(ModSearchBox.Text.Trim()) + "&facets=" + Uri.EscapeDataString("[[\"project_type:mod\"]]") + "&limit=30";
            using var response = await Http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            _foundMods = json.RootElement.GetProperty("hits").EnumerateArray().Select(x => new ModrinthProject
            {
                Id = x.GetProperty("project_id").GetString() ?? "",
                Title = x.GetProperty("title").GetString() ?? "Unknown mod",
                Description = x.TryGetProperty("description", out var d) ? d.GetString() ?? "" : ""
            }).ToList();
            ModResults.ItemsSource = _foundMods;
            ModsStatus.Text = $"Найдено проектов: {_foundMods.Count}. Выбери мод для установки.";
        }
        catch (Exception ex) { ModsStatus.Text = "Ошибка поиска: " + ex.Message; }
        finally { SearchModsButtonState(true); }
    }
    private void SearchModsButtonState(bool enabled)
    {
        foreach (var b in FindVisualChildren<Button>(this)) if ((b.Content as string) == "Найти") b.IsEnabled = enabled;
    }
    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject dep) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(dep); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(dep, i);
            if (child is T t) yield return t;
            foreach (var nested in FindVisualChildren<T>(child)) yield return nested;
        }
    }
    private async void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModResults.SelectedItem is not ModrinthProject project) { ModsStatus.Text = "Сначала выбери мод."; return; }
        try
        {
            ModsStatus.Text = $"Получаем версию {project.Title}...";
            var loader = ((ComboBoxItem)ModLoaderBox.SelectedItem).Content.ToString()!;
            var gameVersion = VersionBox.Text.Trim();
            var query = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id) + "/version?loaders=" + Uri.EscapeDataString("[\"" + loader + "\"]") + "&game_versions=" + Uri.EscapeDataString("[\"" + gameVersion + "\"]");
            using var response = await Http.GetAsync(query);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var version = json.RootElement.EnumerateArray().FirstOrDefault();
            if (version.ValueKind == JsonValueKind.Undefined) { ModsStatus.Text = "Совместимая версия не найдена. Проверь версию игры и загрузчик."; return; }
            var file = version.GetProperty("files").EnumerateArray().FirstOrDefault(f => f.TryGetProperty("primary", out var p) && p.GetBoolean());
            if (file.ValueKind == JsonValueKind.Undefined) file = version.GetProperty("files")[0];
            var fileName = Path.GetFileName(file.GetProperty("filename").GetString() ?? "mod.jar");
            var downloadUrl = file.GetProperty("url").GetString()!;
            var modsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "mods");
            Directory.CreateDirectory(modsDir);
            var bytes = await Http.GetByteArrayAsync(downloadUrl);
            await File.WriteAllBytesAsync(Path.Combine(modsDir, fileName), bytes);
            ModsStatus.Text = $"Установлено: {fileName} → .minecraft/mods";
        }
        catch (Exception ex) { ModsStatus.Text = "Не удалось установить мод: " + ex.Message; }
    }

    private async void ImportModpack_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Modrinth modpack (*.mrpack)|*.mrpack", Title = "Выбери сборку Modrinth" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            PackStatus.Text = "Распаковка и загрузка файлов сборки...";
            var root = Path.Combine(_dataRoot, "Instances");
            Directory.CreateDirectory(root);
            var instanceName = Path.GetFileNameWithoutExtension(dialog.FileName);
            var safeName = string.Concat(instanceName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var target = Path.Combine(root, safeName);
            Directory.CreateDirectory(target);
            using var archive = ZipFile.OpenRead(dialog.FileName);
            var indexEntry = archive.GetEntry("modrinth.index.json") ?? throw new InvalidDataException("В архиве нет modrinth.index.json.");
            using var stream = indexEntry.Open();
            using var doc = await JsonDocument.ParseAsync(stream);
            var files = doc.RootElement.GetProperty("files").EnumerateArray().ToList();
            int done = 0;
            foreach (var item in files)
            {
                var path = item.GetProperty("path").GetString() ?? "";
                if (Path.IsPathRooted(path) || path.Split('/', '\\').Any(p => p == "..")) continue;
                var downloads = item.GetProperty("downloads").EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                if (downloads.Count == 0) continue;
                var output = Path.GetFullPath(Path.Combine(target, path));
                if (!output.StartsWith(Path.GetFullPath(target) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                var data = await Http.GetByteArrayAsync(downloads[0]!);
                await File.WriteAllBytesAsync(output, data);
                done++;
                PackStatus.Text = $"Загружено файлов: {done}/{files.Count}";
            }
            foreach (var folderName in new[] { "overrides", "client-overrides" })
            {
                var prefix = folderName + "/";
                foreach (var entry in archive.Entries.Where(x => x.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    var relative = entry.FullName[prefix.Length..];
                    if (string.IsNullOrWhiteSpace(relative) || relative.Split('/', '\\').Any(p => p == "..")) continue;
                    var output = Path.GetFullPath(Path.Combine(target, relative));
                    if (!output.StartsWith(Path.GetFullPath(target) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                    if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(output); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                    entry.ExtractToFile(output, true);
                }
            }
            PackStatus.Text = $"Сборка импортирована: {target}. Файлы установлены; установка нужного загрузчика ещё не автоматизирована.";
        }
        catch (Exception ex) { PackStatus.Text = "Ошибка импорта: " + ex.Message; }
    }

    private void UploadSkin_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "PNG skin (*.png)|*.png", Title = "Выбери PNG-скин Minecraft" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var folder = Path.Combine(_dataRoot, "Skins");
            Directory.CreateDirectory(folder);
            var name = ValidName(UsernameBox.Text.Trim()) ? UsernameBox.Text.Trim() : "Player";
            var dest = Path.Combine(folder, name + ".png");
            File.Copy(dialog.FileName, dest, true);
            var image = new BitmapImage();
            image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.UriSource = new Uri(dest); image.EndInit(); image.Freeze();
            SkinImage.Source = image;
            SkinStatus.Text = $"Скин сохранён локально: {dest}";
        }
        catch (Exception ex) { SkinStatus.Text = "Не удалось загрузить PNG: " + ex.Message; }
    }
    private void OpenSkinFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = Path.Combine(_dataRoot, "Skins");
        Directory.CreateDirectory(folder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
    }
}
public sealed class OfflineProfile { public string Name { get; set; } = "Player"; }
public sealed class ModrinthProject
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public override string ToString() => Title + " — " + Description;
}