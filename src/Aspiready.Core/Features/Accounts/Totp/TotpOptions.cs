using Aspiready.Core.Common.Branding;

namespace Aspiready.Core.Features.Accounts.Totp;

public sealed class TotpOptions
{
    public const string SectionName = "Totp";

    public string Issuer { get; set; } = ProductIdentity.Current.Display;
}