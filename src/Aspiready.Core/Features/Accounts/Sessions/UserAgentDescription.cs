namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed record UserAgentDescription(string Browser, string OperatingSystem)
{
    public const string Unknown = "Unknown";

    private static readonly (string Marker, string Name)[] Browsers =
    [
        ("Edg/", "Edge"),
        ("EdgA/", "Edge"),
        ("EdgiOS/", "Edge"),
        ("OPR/", "Opera"),
        ("OPiOS/", "Opera"),
        ("SamsungBrowser/", "Samsung Internet"),
        ("Firefox/", "Firefox"),
        ("FxiOS/", "Firefox"),
        ("Chrome/", "Chrome"),
        ("CriOS/", "Chrome"),
        ("Safari/", "Safari"),
    ];

    private static readonly (string Marker, string Name)[] OperatingSystems =
    [
        ("iPhone", "iOS"),
        ("iPod", "iOS"),
        ("iPad", "iPadOS"),
        ("Android", "Android"),
        ("CrOS", "ChromeOS"),
        ("Windows", "Windows"),
        ("Macintosh", "macOS"),
        ("Linux", "Linux"),
        ("X11", "Linux"),
    ];

    public static UserAgentDescription From(string? userAgent)
    {
        return string.IsNullOrWhiteSpace(userAgent)
            ? new UserAgentDescription(Unknown, Unknown)
            : new UserAgentDescription(Find(Browsers, userAgent), Find(OperatingSystems, userAgent));
    }

    private static string Find((string Marker, string Name)[] candidates, string userAgent)
    {
        foreach ((string marker, string name) in candidates)
        {
            if (userAgent.Contains(marker, StringComparison.Ordinal))
            {
                return name;
            }
        }

        return Unknown;
    }
}