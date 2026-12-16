namespace Aspiready.Core.Features.Organizations.People;

public sealed record OrganizationPerson(OrganizationPersonState State, Guid? AccountId, string? Name, Guid? PhotoVersion)
{
    public static OrganizationPerson Former { get; } = new(OrganizationPersonState.Former, AccountId: null, Name: null, PhotoVersion: null);

    public static OrganizationPerson Deleted { get; } = new(OrganizationPersonState.Deleted, AccountId: null, Name: null, PhotoVersion: null);
}