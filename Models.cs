namespace Offlags;
public sealed record DnsProvider(string Name, string Primary, string Secondary, string Description);
public sealed record CheckItem(string Name, string Status, string Detail, bool Good);
public sealed class AppSettings
{
    public bool AutoCheck { get; set; }
    public bool Animations { get; set; } = true;
    public string Language { get; set; } = "Русский";
    public string? Adapter { get; set; }
}