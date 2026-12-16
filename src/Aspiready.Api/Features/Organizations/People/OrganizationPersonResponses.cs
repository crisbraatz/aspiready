using Aspiready.Core.Features.Organizations.People;

namespace Aspiready.Api.Features.Organizations.People;

internal static class OrganizationPersonResponses
{
    public static OrganizationPersonResponse ToResponse(OrganizationPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);

        return new OrganizationPersonResponse(ToText(person.State), person.AccountId, person.Name, person.PhotoVersion);
    }

    private static string ToText(OrganizationPersonState state)
    {
        return state switch
        {
            OrganizationPersonState.Active => "active",
            OrganizationPersonState.Former => "former",
            OrganizationPersonState.Deleted => "deleted",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown person state."),
        };
    }
}