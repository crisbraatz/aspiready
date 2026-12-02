namespace Aspiready.Core.Features.Accounts.Totp;

public sealed class TotpOptions
{
    public const string SectionName = "Totp";

    public string Issuer { get; set; } = "aspiready";
}