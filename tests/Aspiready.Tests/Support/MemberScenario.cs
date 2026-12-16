using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal sealed class MemberScenario : IDisposable
{
    private readonly List<SeededAccount> _accounts = [];

    private MemberScenario(IntegrationFixture fixture, ApiFactory api, SeededOrganization organization, SeededAccount administrator)
    {
        Fixture = fixture;
        Api = api;
        Organization = organization;
        Administrator = administrator;
    }

    public IntegrationFixture Fixture { get; }

    public ApiFactory Api { get; }

    public SeededOrganization Organization { get; }

    public SeededAccount Administrator { get; }

    public Guid OrganizationId => Organization.Organization.Id;

    public string MembersPath => $"/api/organizations/{OrganizationId}/members";

    public string InvitationsPath => $"/api/organizations/{OrganizationId}/invitations";

    public static async Task<MemberScenario> CreateAsync(IntegrationFixture fixture, ApiFactory? api = null, OrganizationStatus status = OrganizationStatus.Active, bool provisioned = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        ApiFactory factory = api ?? await fixture.GetApiAsync().ConfigureAwait(false);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", provisioned: provisioned, status: status).ConfigureAwait(false);
        SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, factory, "administrator@example.test", organization.Organization.Id, name: "Ana Administrator").ConfigureAwait(false);

        return new MemberScenario(fixture, factory, organization, administrator);
    }

    public async Task<SeededAccount> SignInAsync(string email, MembershipRole role = MembershipRole.Member, MembershipStatus status = MembershipStatus.Active, string name = "Totp Person", bool member = true)
    {
        SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(Fixture, Api, email, member ? OrganizationId : null, role, platformAdministrator: false, status, name).ConfigureAwait(false);

        _accounts.Add(account);

        return account;
    }

    public async Task<SeededAccount> SignInPlatformAdministratorAsync(string email)
    {
        SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(Fixture, Api, email, organizationId: null, platformAdministrator: true).ConfigureAwait(false);

        _accounts.Add(account);

        return account;
    }

    public async Task<Guid> AddMemberAsync(string email, string name, MembershipRole role = MembershipRole.Member, MembershipStatus status = MembershipStatus.Active)
    {
        return await OrganizationMembershipSeed.AddMemberAsync(Fixture, Api, email, name, OrganizationId, role, status).ConfigureAwait(false);
    }

    public void Dispose()
    {
        Administrator.Dispose();

        foreach (SeededAccount account in _accounts)
        {
            account.Dispose();
        }
    }
}