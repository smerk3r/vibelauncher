using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text;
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
    private readonly string _settingsFile;
    private LauncherSettings _settings = new();
    private MSession? _elySession;
    private string? _elyClientToken;
    private List<ModrinthProject> _foundMods = [];
    private List<string> _allVersionIds = [];
    private bool _isNavigating;
    private const string CurrentVersion = "0.4.2";
    private bool _updatePromptShown;

    public MainWindow()
    {
        InitializeComponent();
        _settingsFile = Path.Combine(_dataRoot, "settings.json");
        _settings = LoadSettings();
        Closing += (_, _) => SaveCurrentState();
        Loaded += async (_, _) => { await Task.Delay(1000); await CheckForUpdatesAsync(); await LoadModCatalogAsync(); await RefreshVersionsOnStartupAsync(); };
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
        CreateDesktopShortcut();
        Directory.CreateDirectory(_dataRoot);
        UsernameBox.Text = "Войди через Ely.by";
        ProfileLabel.Text = "●  Ely.by не подключён";
        ElyAccountStatus.Text = "Не выполнен вход. Данные аккаунта не сохраняются между запусками лаунчера.";
        VersionFilterBox.SelectedIndex = _settings.VersionFilter switch { "Все версии" => 0, "Снапшоты" => 2, _ => 1 };
        ModLoaderBox.SelectedIndex = _settings.ModLoader switch { "forge" => 1, "neoforge" => 2, "quilt" => 3, _ => 0 };
        ModSearchBox.Text = _settings.ModSearch ?? "";
        var categoryIndex = ModCategoryBox.Items.Cast<ComboBoxItem>().ToList().FindIndex(x => (x.Tag?.ToString() ?? "") == (_settings.ModCategory ?? ""));
        if (categoryIndex >= 0) ModCategoryBox.SelectedIndex = categoryIndex;
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("VibeLauncher/0.4.2 (https://github.com/smerk3r/vibelauncher)");
        CloseAfterPlayCheckBox.IsChecked = _settings.CloseAfterPlay;
        var ramIndex = RamComboBox.Items.Cast<ComboBoxItem>().ToList().FindIndex(item => int.TryParse(item.Tag?.ToString(), out var mb) && mb == _settings.MaximumRamMb);
        RamComboBox.SelectedIndex = ramIndex >= 0 ? ramIndex : 2;
        UpdateRamInfo();
        RamComboBox.SelectionChanged += (_, _) => UpdateRamInfo();
    }


    private async Task CheckForUpdatesAsync()
    {
        if (_updatePromptShown) return;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/smerk3r/vibelauncher/releases/latest");
            request.Headers.UserAgent.ParseAdd("VibeLauncher/" + CurrentVersion);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return; // No published release yet.
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var tag = document.RootElement.TryGetProperty("tag_name", out var tagValue) ? tagValue.GetString() : null;
            var url = document.RootElement.TryGetProperty("html_url", out var urlValue) ? urlValue.GetString() : null;
            var notes = document.RootElement.TryGetProperty("body", out var bodyValue) ? bodyValue.GetString() : "";
            if (string.IsNullOrWhiteSpace(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out var latest) ||
                !Version.TryParse(CurrentVersion, out var current) || latest <= current) return;
            _updatePromptShown = true;
            var dialog = new UpdateNoticeWindow(tag, notes ?? "", url ?? "https://github.com/smerk3r/vibelauncher/releases/latest")
            { Owner = this };
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Проверка обновлений VibeLauncher не удалась: " + ex.Message);
        }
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
    private void UpdatesNav_Click(object s, RoutedEventArgs e) => Navigate(6, "Обновления", "Следи за новостями и обновлениями VibeLauncher в Telegram.");
    private void HelpTelegram_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://t.me/vibeGXbaza") { UseShellExecute = true });
    }

    private LauncherSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsFile))
                return JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(_settingsFile)) ?? new LauncherSettings();
        }
        catch { }
        return new LauncherSettings();
    }

    private void SaveCurrentState()
    {
        try
        {
            Directory.CreateDirectory(_dataRoot);
            _settings.SelectedAccount = _elySession?.Username;
            var selectedVersion = VersionBox.SelectedItem as string ?? VersionBox.Text;
            if (!string.IsNullOrWhiteSpace(selectedVersion)) _settings.SelectedVersion = selectedVersion;
            _settings.VersionFilter = (VersionFilterBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Релизы";
            _settings.ModLoader = (ModLoaderBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "fabric";
            _settings.ModSearch = ModSearchBox.Text;
            _settings.ModCategory = (ModCategoryBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            _settings.CloseAfterPlay = CloseAfterPlayCheckBox.IsChecked == true;
            if (RamComboBox.SelectedItem is ComboBoxItem ramItem && int.TryParse(ramItem.Tag?.ToString(), out var ramMb)) _settings.MaximumRamMb = ramMb;
            File.WriteAllText(_settingsFile, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Debug.WriteLine("Не удалось сохранить настройки VibeLauncher: " + ex.Message); }
    }

    private void UpdateRamInfo()
    {
        if (RamComboBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var mb))
        {
            var availableGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024d / 1024d / 1024d;
            RamInfoText.Text = $"Выбрано: {mb / 1024d:0.#} ГБ • доступно системе примерно {availableGb:0.#} ГБ";
        }
    }

    private async void LoginElyBy_Click(object sender, RoutedEventArgs e)
    {
        var login = ElyLoginBox.Text.Trim();
        var password = ElyPasswordBox.Password;
        var totp = ElyTotpBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            MessageBox.Show("Введи email/ник и пароль от Ely.by.", "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ElyLoginButton.IsEnabled = false;
        ElyAccountStatus.Text = "Подключаемся к Ely.by...";
        try
        {
            var clientToken = _elyClientToken ??= Guid.NewGuid().ToString("N");
            var payload = new
            {
                username = login,
                password = string.IsNullOrWhiteSpace(totp) ? password : password + ":" + totp,
                clientToken,
                requestUser = true
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://authserver.ely.by/auth/authenticate")
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            using var response = await Http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(body);
            if (!response.IsSuccessStatusCode)
            {
                var error = json.RootElement.TryGetProperty("errorMessage", out var message)
                    ? message.GetString()
                    : json.RootElement.TryGetProperty("error", out var code) ? code.GetString() : "Не удалось войти.";
                if (error?.Contains("two factor", StringComparison.OrdinalIgnoreCase) == true)
                    error = "Для аккаунта включена 2FA. Введи код в поле «Код 2FA» и нажми вход ещё раз.";
                ElyAccountStatus.Text = error ?? "Ошибка авторизации Ely.by.";
                MessageBox.Show(ElyAccountStatus.Text, "Ely.by", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var root = json.RootElement;
            var accessToken = root.GetProperty("accessToken").GetString();
            var profile = root.GetProperty("selectedProfile");
            var uuid = profile.GetProperty("id").GetString();
            var playerName = profile.GetProperty("name").GetString();
            if (string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(uuid) || string.IsNullOrWhiteSpace(playerName))
                throw new InvalidDataException("Ely.by вернул неполные данные игрового профиля.");

            _elySession = new MSession(playerName, accessToken, uuid);
            UsernameBox.Text = playerName;
            ProfileLabel.Text = "●  Ely.by: " + playerName;
            ElyAccountStatus.Text = "Успешный вход: " + playerName + ". Пароль не сохранён.";
            ElyLogoutButton.IsEnabled = true;
            ElyPasswordBox.Clear();
            ElyTotpBox.Clear();
            SaveCurrentState();
        }
        catch (JsonException)
        {
            ElyAccountStatus.Text = "Ely.by вернул некорректный ответ. Попробуй позже.";
        }
        catch (Exception ex)
        {
            ElyAccountStatus.Text = "Ошибка входа: " + ex.Message;
        }
        finally
        {
            ElyLoginButton.IsEnabled = true;
        }
    }

    private void LogoutElyBy_Click(object sender, RoutedEventArgs e)
    {
        _elySession = null;
        _elyClientToken = null;
        UsernameBox.Text = "Войди через Ely.by";
        ProfileLabel.Text = "●  Ely.by не подключён";
        ElyAccountStatus.Text = "Выход выполнен.";
        ElyLogoutButton.IsEnabled = false;
        SaveCurrentState();
    }

    private async Task<string> EnsureAuthlibInjectorAsync()
    {
        Directory.CreateDirectory(_dataRoot);
        var injectorPath = Path.Combine(_dataRoot, "authlib-injector.jar");
        if (File.Exists(injectorPath) && new FileInfo(injectorPath).Length > 50_000)
            return injectorPath;

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/yushijinhun/authlib-injector/releases/latest");
        request.Headers.UserAgent.ParseAdd("VibeLauncher/" + CurrentVersion);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var assets = release.RootElement.GetProperty("assets");
        string? downloadUrl = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString() ?? "";
            if (name.Contains("authlib-injector", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            {
                downloadUrl = asset.GetProperty("browser_download_url").GetString();
                if (!string.IsNullOrWhiteSpace(downloadUrl)) break;
            }
        }
        if (string.IsNullOrWhiteSpace(downloadUrl))
            throw new InvalidOperationException("Не найден JAR-файл authlib-injector в последнем релизе.");
        using var jarResponse = await Http.GetAsync(downloadUrl);
        jarResponse.EnsureSuccessStatusCode();
        var bytes = await jarResponse.Content.ReadAsByteArrayAsync();
        if (bytes.Length < 50_000) throw new InvalidDataException("Загруженный authlib-injector выглядит повреждённым.");
        await File.WriteAllBytesAsync(injectorPath, bytes);
        return injectorPath;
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
        var selected = VersionBox.SelectedItem as string ?? VersionBox.Text;
        if (string.IsNullOrWhiteSpace(selected)) selected = _settings.SelectedVersion ?? "";
        var filter = (VersionFilterBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Все версии";
        IEnumerable<string> filtered = _allVersionIds;
        if (filter == "Релизы") filtered = filtered.Where(IsReleaseVersion);
        else if (filter == "Снапшоты") filtered = filtered.Where(IsSnapshotVersion);
        var items = filtered.ToList();
        VersionBox.ItemsSource = items;
        if (items.Contains(selected)) VersionBox.SelectedItem = selected;
        else if (items.Count > 0) VersionBox.SelectedIndex = 0;
        else VersionBox.SelectedIndex = -1;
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
        var username = _elySession?.Username ?? "";
        var gameVersion = VersionBox.Text.Trim();
        if (_elySession is null)
        {
            MessageBox.Show("Сначала войди в настоящий аккаунт Ely.by во вкладке «Аккаунты». Офлайн-профили отключены.", "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var loader = (ModLoaderBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.ToLowerInvariant() ?? "fabric";
        if (!ValidName(username)) { MessageBox.Show("Никнейм должен содержать 3–16 символов: латинские буквы, цифры или _.", "VibeLauncher"); return; }
        if (string.IsNullOrWhiteSpace(gameVersion)) { MessageBox.Show("Выбери версию Minecraft.", "VibeLauncher"); return; }
        if (loader != "fabric")
        {
            MessageBox.Show($"Сейчас автоматическая установка загрузчика и запуск модов реализованы для Fabric. Выбран {loader}. Выбери Fabric в разделе «Моды».", "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        PlayButton.IsEnabled = false;
        try
        {
            StatusText.Text = $"Проверка и загрузка Minecraft {gameVersion}...";
            await _launcher.InstallAsync(gameVersion);

            StatusText.Text = "Устанавливаем Fabric Loader...";
            var fabricProfile = await InstallFabricLoaderAsync(gameVersion);

            StatusText.Text = "Подготавливаем авторизацию Ely.by...";
            var injectorPath = await EnsureAuthlibInjectorAsync();
            var options = new MLaunchOption
            {
                Session = _elySession,
                MaximumRamMb = _settings.MaximumRamMb,
                ExtraJvmArguments = new[] { MArgument.FromCommandLine($"-javaagent:\"{injectorPath}\"=ely.by") },
                GameLauncherName = "VibeLauncher",
                GameLauncherVersion = CurrentVersion
            };
            StatusText.Text = $"Запуск Minecraft {gameVersion} с Fabric...";
            var process = await _launcher.BuildProcessAsync(fabricProfile, options);
            process.Start();
            StatusText.Text = $"Minecraft запущен с Fabric: {fabricProfile}";
            if (_settings.CloseAfterPlay) Close();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось запустить игру с модами.";
            MessageBox.Show($"Ошибка запуска с Fabric: {ex.Message}\n\nПроверь подключение к интернету и наличие Java. Убедись, что моды подходят к выбранной версии Minecraft и Fabric.", "VibeLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { PlayButton.IsEnabled = true; }
    }

    private async Task<string> InstallFabricLoaderAsync(string gameVersion)
    {
        var versionsDirectory = Path.Combine(_minecraftPath.BasePath, "versions");
        Directory.CreateDirectory(versionsDirectory);
        var existing = Directory.EnumerateDirectories(versionsDirectory, $"fabric-loader-*-{gameVersion}")
            .Where(d => File.Exists(Path.Combine(d, Path.GetFileName(d) + ".json")))
            .OrderByDescending(Directory.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (existing != null) return Path.GetFileName(existing);

        var installerList = await Http.GetStringAsync("https://meta.fabricmc.net/v2/versions/installer");
        using var installerJson = JsonDocument.Parse(installerList);
        var installer = installerJson.RootElement.EnumerateArray()
            .FirstOrDefault(x => x.TryGetProperty("stable", out var stable) && stable.GetBoolean());
        if (installer.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("Не удалось получить официальный установщик Fabric.");

        var installerUrl = installer.GetProperty("url").GetString()
            ?? throw new InvalidOperationException("Fabric API не вернул ссылку на установщик.");
        var toolsDirectory = Path.Combine(_dataRoot, "Tools");
        Directory.CreateDirectory(toolsDirectory);
        var installerPath = Path.Combine(toolsDirectory, "fabric-installer.jar");
        var installerBytes = await Http.GetByteArrayAsync(installerUrl);
        await File.WriteAllBytesAsync(installerPath, installerBytes);

        var java = FindJavaExecutable(_minecraftPath.BasePath);
        var startInfo = new ProcessStartInfo(java)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = _minecraftPath.BasePath
        };
        startInfo.ArgumentList.Add("-jar");
        startInfo.ArgumentList.Add(installerPath);
        startInfo.ArgumentList.Add("client");
        startInfo.ArgumentList.Add("-dir");
        startInfo.ArgumentList.Add(_minecraftPath.BasePath);
        startInfo.ArgumentList.Add("-mcversion");
        startInfo.ArgumentList.Add(gameVersion);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить установщик Fabric.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await stdoutTask;
        var error = await stderrTask;
        if (process.ExitCode != 0)
            throw new InvalidOperationException("Установщик Fabric завершился с ошибкой. " + (string.IsNullOrWhiteSpace(error) ? output : error));

        var installed = Directory.EnumerateDirectories(versionsDirectory, $"fabric-loader-*-{gameVersion}")
            .Where(d => File.Exists(Path.Combine(d, Path.GetFileName(d) + ".json")))
            .OrderByDescending(Directory.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (installed == null)
            throw new DirectoryNotFoundException("Fabric Installer завершился, но профиль Fabric не найден в папке versions.");
        return Path.GetFileName(installed);
    }

    private static string FindJavaExecutable(string gameDirectory)
    {
        var candidates = new List<string>();
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
        {
            candidates.Add(Path.Combine(javaHome, "bin", "java.exe"));
            candidates.Add(Path.Combine(javaHome, "bin", "java"));
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var folder in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            candidates.Add(Path.Combine(folder.Trim('"'), "java.exe"));

        var runtimeDirectory = Path.Combine(gameDirectory, "runtime");
        if (Directory.Exists(runtimeDirectory))
        {
            try { candidates.AddRange(Directory.EnumerateFiles(runtimeDirectory, "java.exe", SearchOption.AllDirectories)); }
            catch { }
        }

        return candidates.FirstOrDefault(File.Exists) ?? "java";
    }

    private async Task RefreshVersionsOnStartupAsync()
    {
        if (_allVersionIds.Count == 0) await RefreshVersionsAsync();
    }

    private async Task RefreshVersionsAsync()
    {
        try
        {
            StatusText.Text = "Загружаем полный список версий Minecraft...";
            var versions = await _launcher.GetAllVersionsAsync();
            _allVersionIds = versions.Select(v => v.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
            ApplyVersionFilter();
            StatusText.Text = $"Доступно версий: {_allVersionIds.Count}.";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось получить версии: " + ex.Message; }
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
    private async Task LoadModCatalogAsync()
    {
        await FetchModrinthProjectsAsync("", "");
        ModResults.ItemsSource = null;
        ModResults.ItemsSource = _foundMods;
        ModsStatus.Text = "Популярные моды загружены. OptiFine доступен через официальный сайт.";
    }

    private async Task FetchModrinthProjectsAsync(string query, string category)
    {
        ModsStatus.Text = "Загружаем каталог Modrinth...";
        var facets = new List<string> { "[\"project_type:mod\"]" };
        if (!string.IsNullOrWhiteSpace(category)) facets.Add("[\"categories:" + category + "\"]");
        var url = "https://api.modrinth.com/v2/search?query=" + Uri.EscapeDataString(query) +
                  "&facets=" + Uri.EscapeDataString("[" + string.Join(",", facets) + "]") +
                  "&index=downloads&limit=60";
        using var response = await Http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        _foundMods = json.RootElement.GetProperty("hits").EnumerateArray().Select(item => new ModrinthProject
        {
            Id = item.GetProperty("project_id").GetString() ?? "",
            Title = item.GetProperty("title").GetString() ?? "Unknown mod",
            Description = item.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
            Author = item.TryGetProperty("author", out var author) ? author.GetString() ?? "" : "",
            Downloads = item.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0
        }).ToList();
        _foundMods.Add(new ModrinthProject
        {
            Id = "optifine-official",
            Title = "OptiFine",
            Description = "Отдельный оптимизационный мод. Официальная загрузка доступна на сайте разработчика.",
            IsExternal = true
        });
    }

    private async void ModCategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ModCategoryBox.SelectedItem is not ComboBoxItem item) return;
        try
        {
            var category = item.Tag?.ToString() ?? "";
            await FetchModrinthProjectsAsync(ModSearchBox.Text.Trim(), category);
            ModResults.ItemsSource = null;
            ModResults.ItemsSource = _foundMods;
            ModsStatus.Text = $"Проектов в категории: {_foundMods.Count}.";
        }
        catch (Exception ex) { ModsStatus.Text = "Ошибка каталога: " + ex.Message; }
    }

    private async void SearchMods_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var category = (ModCategoryBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            await FetchModrinthProjectsAsync(ModSearchBox.Text.Trim(), category);
            ModResults.ItemsSource = null;
            ModResults.ItemsSource = _foundMods;
            ModsStatus.Text = $"Найдено проектов: {_foundMods.Count}. Выбери мод.";
        }
        catch (Exception ex) { ModsStatus.Text = "Ошибка поиска: " + ex.Message; }
    }

    private void ModResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModResults.SelectedItem is not ModrinthProject project) return;
        ModDetailTitle.Text = project.Title;
        ModDetailDescription.Text = project.Description;
        ModDetailMeta.Text = project.IsExternal
            ? "Источник: официальный сайт OptiFine"
            : $"Автор: {project.Author}\nЗагрузки: {project.Downloads:N0}\nMinecraft: {VersionBox.Text}";
        InstallModButton.Content = project.IsExternal ? "Открыть официальный сайт" : "Установить выбранный мод";
    }

    private void OptiFine_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://optifine.net/downloads") { UseShellExecute = true });
    }

    private async void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModResults.SelectedItem is not ModrinthProject project) { ModsStatus.Text = "Сначала выбери мод."; return; }
        if (project.IsExternal)
        {
            OptiFine_Click(sender, e);
            ModsStatus.Text = "Открыт официальный сайт OptiFine. Его нельзя установить этой кнопкой.";
            return;
        }
        try
        {
            var loader = (ModLoaderBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.ToLowerInvariant() ?? "fabric";
            if (loader != "fabric")
            {
                ModsStatus.Text = "Установка модов сейчас настроена для Fabric. Выбери fabric в списке загрузчиков.";
                return;
            }

            var gameVersion = VersionBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(gameVersion))
            {
                ModsStatus.Text = "Сначала выбери версию Minecraft на главной странице.";
                return;
            }

            ModsStatus.Text = $"Получаем версию {project.Title} для Minecraft {gameVersion}...";
            var query = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id) + "/version?loaders=" + Uri.EscapeDataString("[\"" + loader + "\"]") + "&game_versions=" + Uri.EscapeDataString("[\"" + gameVersion + "\"]");
            using var response = await Http.GetAsync(query);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var version = json.RootElement.EnumerateArray().FirstOrDefault();
            if (version.ValueKind == JsonValueKind.Undefined) { ModsStatus.Text = "Для этой версии Minecraft не найдена совместимая версия мода Fabric."; return; }

            var modsDir = Path.Combine(_minecraftPath.BasePath, "mods");
            Directory.CreateDirectory(modsDir);
            var installedFiles = new List<string>();
            var file = version.GetProperty("files").EnumerateArray().FirstOrDefault(f => f.TryGetProperty("primary", out var p) && p.GetBoolean());
            if (file.ValueKind == JsonValueKind.Undefined) file = version.GetProperty("files")[0];
            var fileName = Path.GetFileName(file.GetProperty("filename").GetString() ?? "mod.jar");
            var downloadUrl = file.GetProperty("url").GetString()
                ?? throw new InvalidDataException("Modrinth не вернул ссылку на файл мода.");
            var bytes = await Http.GetByteArrayAsync(downloadUrl);
            var modPath = Path.Combine(modsDir, fileName);
            await File.WriteAllBytesAsync(modPath, bytes);
            installedFiles.Add(fileName);

            // Install required Modrinth project dependencies (for example Fabric API) automatically.
            if (version.TryGetProperty("dependencies", out var dependencies) && dependencies.ValueKind == JsonValueKind.Array)
            {
                foreach (var dependency in dependencies.EnumerateArray())
                {
                    if (!dependency.TryGetProperty("dependency_type", out var type) ||
                        !string.Equals(type.GetString(), "required", StringComparison.OrdinalIgnoreCase) ||
                        !dependency.TryGetProperty("project_id", out var projectIdElement))
                        continue;

                    var dependencyId = projectIdElement.GetString();
                    if (string.IsNullOrWhiteSpace(dependencyId) || dependencyId == project.Id) continue;
                    var dependencyVersionUrl = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(dependencyId) +
                        "/version?loaders=" + Uri.EscapeDataString("[\"" + loader + "\"]") +
                        "&game_versions=" + Uri.EscapeDataString("[\"" + gameVersion + "\"]");
                    using var dependencyResponse = await Http.GetAsync(dependencyVersionUrl);
                    dependencyResponse.EnsureSuccessStatusCode();
                    using var dependencyJson = JsonDocument.Parse(await dependencyResponse.Content.ReadAsStringAsync());
                    var dependencyVersion = dependencyJson.RootElement.EnumerateArray().FirstOrDefault();
                    if (dependencyVersion.ValueKind == JsonValueKind.Undefined) continue;
                    var dependencyFile = dependencyVersion.GetProperty("files").EnumerateArray()
                        .FirstOrDefault(f => f.TryGetProperty("primary", out var p) && p.GetBoolean());
                    if (dependencyFile.ValueKind == JsonValueKind.Undefined)
                        dependencyFile = dependencyVersion.GetProperty("files")[0];
                    var dependencyName = Path.GetFileName(dependencyFile.GetProperty("filename").GetString() ?? "dependency.jar");
                    var dependencyPath = Path.Combine(modsDir, dependencyName);
                    if (File.Exists(dependencyPath)) continue;
                    var dependencyUrl = dependencyFile.GetProperty("url").GetString();
                    if (string.IsNullOrWhiteSpace(dependencyUrl)) continue;
                    await File.WriteAllBytesAsync(dependencyPath, await Http.GetByteArrayAsync(dependencyUrl));
                    installedFiles.Add(dependencyName);
                }
            }

            ModsStatus.Text = $"Установлено файлов: {installedFiles.Count}. Папка: {modsDir}. Для запуска выбери тот же загрузчик и версию Minecraft, что указаны при установке мода.";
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
public sealed class LauncherSettings
{
    public string? SelectedAccount { get; set; } = "Player";
    public string? SelectedVersion { get; set; }
    public string VersionFilter { get; set; } = "Релизы";
    public string ModLoader { get; set; } = "fabric";
    public string? ModSearch { get; set; } = "";
    public string? ModCategory { get; set; } = "";
    public bool CloseAfterPlay { get; set; } = false;
    public int MaximumRamMb { get; set; } = 4096;
}

public sealed class ModrinthProject
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Author { get; set; } = "";
    public long Downloads { get; set; }
    public bool IsExternal { get; set; }
    public override string ToString() => Title + " — " + Description;
}