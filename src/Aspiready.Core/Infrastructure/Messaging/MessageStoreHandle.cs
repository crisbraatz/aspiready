using Wolverine.Postgresql;

namespace Aspiready.Core.Infrastructure.Messaging;

public sealed class MessageStoreHandle(IPostgresqlBackedPersistence persistence)
{
    public IPostgresqlBackedPersistence Persistence { get; } = persistence;
}