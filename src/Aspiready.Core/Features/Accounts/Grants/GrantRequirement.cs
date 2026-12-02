namespace Aspiready.Core.Features.Accounts.Grants;

public sealed record GrantRequirement(Guid AccountId, string Action, string? ResourceId, Guid? OrganizationId)
{
    public static GrantRequirement ForAccount(Guid accountId, string action)
    {
        return new GrantRequirement(accountId, action, accountId.ToString(), OrganizationId: null);
    }
}