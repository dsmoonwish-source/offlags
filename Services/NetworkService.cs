using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Offlags.Services;

public sealed class NetworkService
{
    public static readonly DnsProvider[] Providers =
    [
        new("Cloudflare", "1.1.1.1", "1.0.0.1", "Быстрый публичный DNS"),
        new("Google DNS", "8.8.8.8", "8.8.4.4", "Публичный DNS от Google"),
        new("Quad9", "9.9.9.9", "149.112.112.112", "DNS с блокировкой известных вредоносных доменов"),
        new("OpenDNS", "208.67.222.222", "208.67.220.220", "Публичный DNS Cisco"),
        new("AdGuard DNS", "94.140.14.14", "94.140.15.15", "DNS с фильтрацией рекламы и трекеров")
    ];

    public string[] GetAdapters() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.OperationalStatus == OperationalStatus.Up)
        .Select(n => n.Name).OrderBy(n => n).ToArray();

    public string GetAdapterInfo(string? name)
    {
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == name);
        if (nic is null) return "Сетевой адаптер не выбран";
        var props = nic.GetIPProperties();
        var gateway = props.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "не найден";
        var ip = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "не назначен";
        var dns = string.Join(", ", props.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()));
        return $"IP: {ip}    Шлюз: {gateway}\nDNS: {(string.IsNullOrWhiteSpace(dns) ? "не определён" : dns)}";
    }

    public async Task<List<CheckItem>> DiagnoseAsync(string? adapter, IProgress<string>? progress = null)
    {
        var result = new List<CheckItem>();
        progress?.Report("Проверка сетевого адаптера…");
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == adapter);
        bool adapterUp = nic?.OperationalStatus == OperationalStatus.Up;
        result.Add(new("Сетевой адаптер", adapterUp ? "Работает" : "Проблема", adapterUp ? adapter ?? "Подключён" : "Адаптер недоступен или отключён", adapterUp));

        progress?.Report("Проверка шлюза…");
        var gateway = nic?.GetIPProperties().GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
        bool gatewayOk = gateway is not null && await PingAsync(gateway.ToString(), 1800) is not null;
        result.Add(new("Шлюз", gatewayOk ? "Доступен" : "Нет ответа", gateway?.ToString() ?? "Шлюз не найден", gatewayOk));

        progress?.Report("Проверка DNS-разрешения…");
        try {
            var addresses = await Dns.GetHostAddressesAsync("example.com").WaitAsync(TimeSpan.FromSeconds(4));
            result.Add(new("DNS", "Работает", $"example.com → {addresses.FirstOrDefault()}", true));
        } catch (Exception ex) { result.Add(new("DNS", "Ошибка", ex.Message, false)); }

        progress?.Report("Проверка доступа в интернет…");
        var ping = await PingAsync("1.1.1.1", 2500);
        result.Add(new("Интернет / Ping", ping is null ? "Нет ответа" : "Доступен", ping is null ? "1.1.1.1 не ответил на ICMP-запрос" : $"Ответ за {ping.Value} мс", ping is not null));

        progress?.Report("Проверка публичных DNS…");
        var dnsPing = await PingAsync("8.8.8.8", 1800);
        result.Add(new("Публичный DNS", dnsPing is null ? "Не отвечает на Ping" : "Доступен", "8.8.8.8 (ICMP может блокироваться сервером)", dnsPing is not null));
        return result;
    }

    private static async Task<long?> PingAsync(string host, int timeout)
    {
        try {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeout);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        } catch { return null; }
    }

    public async Task<string> ApplyDnsAsync(string adapter, string primary, string secondary)
    {
        if (!IPAddress.TryParse(primary, out _) || !IPAddress.TryParse(secondary, out _))
            throw new ArgumentException("Укажите корректные IPv4-адреса DNS.");
        string a = adapter.Replace("'", "''");
        string script = $"Set-DnsClientServerAddress -InterfaceAlias '{a}' -ServerAddresses @('{primary}','{secondary}'); Clear-DnsClientCache";
        return await RunElevatedPowerShell(script);
    }

    public async Task<string> RestoreAutomaticDnsAsync(string adapter)
    {
        string a = adapter.Replace("'", "''");
        return await RunElevatedPowerShell($"Set-DnsClientServerAddress -InterfaceAlias '{a}' -ResetServerAddresses; Clear-DnsClientCache");
    }

    public async Task<string> RepairAsync(string action)
    {
        string script = action switch {
            "flush" => "Clear-DnsClientCache",
            "winsock" => "netsh winsock reset",
            "renew" => "ipconfig /renew",
            "adapter" => "Get-NetAdapter | Where-Object Status -eq 'Up' | Restart-NetAdapter -Confirm:$false",
            _ => throw new ArgumentException("Неизвестная операция")
        };
        return await RunElevatedPowerShell(script);
    }

    private static async Task<string> RunElevatedPowerShell(string script)
    {
        string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encoded}") {
            UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить PowerShell.");
        await Task.Run(process.WaitForExit);
        if (process.ExitCode != 0) throw new InvalidOperationException($"Операция завершилась с кодом {process.ExitCode}.");
        return "Операция выполнена успешно.";
    }
}