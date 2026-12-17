namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class GeneralRateLimitOptions
{
    public int AnonymousPerClientAddress { get; set; } = 120;

    public int ClientAddressCeiling { get; set; } = 2400;

    public int Account { get; set; } = 600;

    public int Organization { get; set; } = 6000;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    public bool IsValid()
    {
        return AnonymousPerClientAddress > 0
            && Account > 0
            && Organization > 0
            && ClientAddressCeiling >= AnonymousPerClientAddress
            && Window >= TimeSpan.FromSeconds(1);
    }

    public RateLimitPolicyOptions For(GeneralRateLimitLayer layer)
    {
        int permitLimit = layer switch
        {
            GeneralRateLimitLayer.AnonymousPerClientAddress => AnonymousPerClientAddress,
            GeneralRateLimitLayer.ClientAddressCeiling => ClientAddressCeiling,
            GeneralRateLimitLayer.Account => Account,
            GeneralRateLimitLayer.Organization => Organization,
            _ => throw new ArgumentOutOfRangeException(nameof(layer), "Unknown general rate limit layer."),
        };

        return new RateLimitPolicyOptions { PermitLimit = permitLimit, Window = Window };
    }
}