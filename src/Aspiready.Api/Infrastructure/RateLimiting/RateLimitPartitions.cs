namespace Aspiready.Api.Infrastructure.RateLimiting;

[Flags]
internal enum RateLimitPartitions
{
    ClientAddress = 1,
    Account = 2,
    Organization = 4,

    ClientAddressAndAccount = ClientAddress | Account,
}