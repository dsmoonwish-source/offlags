using System.IO;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Offlags.Services;

namespace Offlags;

public partial class MainWindow : Window
{
    private readonly NetworkService _network = new();
    private readonly SettingsStore _store = new();
    private readonly AppSettings _settings;
    private readonly ObservableCollection<CheckItem> _checks = [];
    private readonly Grid[] _pages;
    private bool _diagnosticHadErrors;

    public MainWindow()
    {
        InitializeComponent();
        _settings = _store.Load();
        _pages = [HomePage, DnsPage, MonitorPage, LogsPage, SettingsPage, AboutPage];
        CheckResults.ItemsSource = _checks;
        DnsList.ItemsSource = NetworkService.Providers;
        AnimationsCheck.IsChecked = _settings.Animations;
        AutoCheckCheck.IsChecked = _settings.AutoCheck;
        var adapters = _network.GetAdapters();
        AdapterCombo.ItemsSource = adapters;
        if (adapters.Length > 0) AdapterCombo.SelectedItem = adapters.Contains(_settings.Adapter) ? _settings.Adapter : adapters[0];
        RefreshMonitor();
        if (_settings.AutoCheck) Loaded += async (_, _) => await RunDiagnosis();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ClickCount == 2) Maximize_Click(sender, e); else DragMove(); }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b) return;
        string tag = b.Tag?.ToString() ?? "Home";
        for (int i = 0; i < _pages.Length; i++) _pages[i].Visibility = Visibility.Collapsed;
        Grid page = tag switch { "Dns" => DnsPage, "Monitor" => MonitorPage, "Logs" => LogsPage, "Settings" => SettingsPage, "About" => AboutPage, _ => HomePage };
        page.Visibility = Visibility.Visible;
        if (_settings.Animations) {
            page.Opacity = 0;
            var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220));
            page.BeginAnimation(OpacityProperty, animation);
        }
        if (tag == "Logs") LoadLogs();
        if (tag == "Monitor") RefreshMonitor();
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await RunDiagnosis();
    private async Task RunDiagnosis()
    {
        CheckButton.IsEnabled = false; RepairButton.IsEnabled = false; ScanProgress.Visibility = Visibility.Visible;
        ScanProgress.IsIndeterminate = true; HomeStatus.Text = "Проверка соединения"; HomeDetail.Text = "Выполняется диагностика сети…"; _checks.Clear();
        var progress = new Progress<string>(s => HomeDetail.Text = s);
        try {
            var results = await _network.DiagnoseAsync(SelectedAdapter, progress);
            foreach (var item in results) _checks.Add(item);
            _diagnosticHadErrors = results.Any(r => !r.Good);
            HomeStatus.Text = _diagnosticHadErrors ? "Обнаружены проблемы" : "Интернет работает";
            HomeDetail.Text = _diagnosticHadErrors ? "Некоторые проверки завершились с ошибкой" : "Ошибок не обнаружено";
            RepairButton.IsEnabled = _diagnosticHadErrors;
            SettingsStore.Log($"Диагностика завершена. Проблемы: {_diagnosticHadErrors}");
        } catch (Exception ex) { HomeStatus.Text = "Ошибка диагностики"; HomeDetail.Text = ex.Message; SettingsStore.Log("Ошибка диагностики: " + ex.Message); }
        finally { ScanProgress.Visibility = Visibility.Collapsed; ScanProgress.IsIndeterminate = false; CheckButton.IsEnabled = true; }
    }

    private async void Repair_Click(object sender, RoutedEventArgs e)
    {
        var choice = MessageBox.Show("Выполнить базовое исправление: очистить DNS-кэш? Для других операций используйте отдельные кнопки ниже.", "offlags — исправление", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (choice != MessageBoxResult.OK) return;
        try {
            HomeDetail.Text = "Очистка DNS-кэша…";
            await _network.RepairAsync("flush");
            HomeStatus.Text = "Исправление выполнено";
            HomeDetail.Text = "DNS-кэш очищен. Запустите проверку повторно.";
            SettingsStore.Log("Выполнена очистка DNS-кэша.");
        } catch (System.ComponentModel.Win32Exception) { HomeDetail.Text = "Запрос прав администратора отменён."; }
        catch (Exception ex) { HomeDetail.Text = ex.Message; SettingsStore.Log("Ошибка исправления: " + ex.Message); }
    }

    private async void RepairAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string action) return;
        string label = action switch { "flush" => "очистить DNS-кэш", "winsock" => "сбросить Winsock (потребуется перезагрузка)", "renew" => "обновить IP-адрес (соединение может кратковременно прерваться)", "adapter" => "перезапустить активные сетевые адаптеры", _ => "выполнить операцию" };
        if (MessageBox.Show($"Вы действительно хотите {label}?", "offlags — подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            HomeDetail.Text = "Выполняется операция…";
            button.IsEnabled = false;
            var message = await _network.RepairAsync(action);
            HomeStatus.Text = "Операция выполнена";
            HomeDetail.Text = message;
            SettingsStore.Log($"Выполнена операция: {action}");
            if (action == "winsock") MessageBox.Show("Сброс Winsock выполнен. Для применения изменений рекомендуется перезагрузить Windows.", "offlags", MessageBoxButton.OK, MessageBoxImage.Information);
            RefreshMonitor();
        }
        catch (System.ComponentModel.Win32Exception) { HomeDetail.Text = "Операция отменена: права администратора не предоставлены."; }
        catch (Exception ex) { HomeDetail.Text = ex.Message; SettingsStore.Log($"Ошибка операции {action}: {ex.Message}"); }
        finally { button.IsEnabled = true; }
    }

    private async void ApplyDns_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DnsProvider provider }) return;
        if (string.IsNullOrWhiteSpace(SelectedAdapter)) { DnsStatus.Text = "Сначала выберите сетевой адаптер."; return; }
        if (MessageBox.Show($"Установить {provider.Name} для адаптера «{SelectedAdapter}»?", "Изменение DNS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try {
            DnsStatus.Text = "Применение настроек…";
            DnsStatus.Text = await _network.ApplyDnsAsync(SelectedAdapter!, provider.Primary, provider.Secondary);
            DnsStatus.Text += " DNS-кэш очищен.";
            SettingsStore.Log($"DNS изменён на {provider.Name} ({provider.Primary}, {provider.Secondary})");
            RefreshMonitor();
        } catch (System.ComponentModel.Win32Exception) { DnsStatus.Text = "Изменение отменено: права администратора не предоставлены."; }
        catch (Exception ex) { DnsStatus.Text = "Не удалось изменить DNS: " + ex.Message; SettingsStore.Log("Ошибка смены DNS: " + ex.Message); }
    }

    private async void AutoDns_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SelectedAdapter)) return;
        if (MessageBox.Show("Вернуть автоматическое получение DNS для выбранного адаптера?", "Автоматический DNS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { DnsStatus.Text = await _network.RestoreAutomaticDnsAsync(SelectedAdapter!); SettingsStore.Log("Включено автоматическое получение DNS."); RefreshMonitor(); }
        catch (System.ComponentModel.Win32Exception) { DnsStatus.Text = "Операция отменена."; }
        catch (Exception ex) { DnsStatus.Text = ex.Message; }
    }

    private void Adapter_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (IsLoaded) RefreshMonitor(); }
    private string? SelectedAdapter => AdapterCombo.SelectedItem?.ToString();
    private void RefreshMonitor_Click(object sender, RoutedEventArgs e) => RefreshMonitor();
    private void RefreshMonitor() { if (AdapterInfo is not null) AdapterInfo.Text = _network.GetAdapterInfo(SelectedAdapter); }
    private void LoadLogs() { LogsText.Text = File.Exists(SettingsStore.LogPath) ? File.ReadAllText(SettingsStore.LogPath) : "Журнал пока пуст."; LogsText.ScrollToEnd(); }
    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings.Animations = AnimationsCheck.IsChecked == true;
        _settings.AutoCheck = AutoCheckCheck.IsChecked == true;
        _settings.Adapter = SelectedAdapter;
        _store.Save(_settings);
        SettingsStatus.Text = "Настройки сохранены.";
    }
}
