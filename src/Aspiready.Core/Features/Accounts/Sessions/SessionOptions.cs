namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed class SessionOptions
{
    public const string SectionName = "Sessions";

    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromHours(8);

    public TimeSpan AbsoluteLifetime { get; set; } = TimeSpan.FromHours(24);
}