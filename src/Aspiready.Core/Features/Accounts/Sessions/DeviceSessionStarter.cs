using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Accounts.Sessions;

public static class DeviceSessionStarter
{
    public static StartedDeviceSession Start(PlatformDbContext platform, Account account, string? userAgent, string clientAddressHash, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(account);

        StartedDeviceSession started = Start(platform, account.Id, userAgent, clientAddressHash, now);
        account.LastAccessAt = now;

        return started;
    }

    public static StartedDeviceSession Start(PlatformDbContext platform, Guid accountId, string? userAgent, string clientAddressHash, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentException.ThrowIfNullOrEmpty(clientAddressHash);

        string token = SessionToken.Generate();
        Guid sessionId = Guid.CreateVersion7(now);
        UserAgentDescription description = UserAgentDescription.From(userAgent);

        _ = platform.DeviceSessions.Add(new DeviceSession
        {
            Id = sessionId,
            AccountId = accountId,
            TokenHash = SessionToken.Hash(token),
            Browser = description.Browser,
            OperatingSystem = description.OperatingSystem,
            CreatedAt = now,
            LastUsedAt = now,
        });

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = accountId,
            Action = AuditActions.SignedIn,
            SubjectId = sessionId,
            ClientAddressHash = clientAddressHash,
        });

        return new StartedDeviceSession(sessionId, token);
    }
}