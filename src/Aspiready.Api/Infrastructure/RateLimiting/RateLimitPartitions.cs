namespace Aspiready.Api.Infrastructure.RateLimiting;

[Flags]
internal enum RateLimitPartitions
{
    ClientAddress = 1,
    Account = 2,

    ClientAddressAndAccount = ClientAddress | Account,
}