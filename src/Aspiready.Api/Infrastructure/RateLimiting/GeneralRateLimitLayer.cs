namespace Aspiready.Api.Infrastructure.RateLimiting;

internal enum GeneralRateLimitLayer
{
    AnonymousPerClientAddress,
    ClientAddressCeiling,
    Account,
    Organization,
}