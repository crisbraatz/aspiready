using Aspiready.Core.Features.Platform.Accounts;

namespace Aspiready.Tests.Features.Platform.Accounts;

[Trait("Category", "Unit")]
public sealed class PlatformAccountChangeDecisionTests
{
    [Theory]
    [InlineData(PlatformAccountChange.Block, false)]
    [InlineData(PlatformAccountChange.Unblock, false)]
    [InlineData(PlatformAccountChange.GrantAdministrator, true)]
    [InlineData(PlatformAccountChange.RevokeAdministrator, true)]
    public void OnlyTheAdministratorChangesNeedAGrant(PlatformAccountChange change, bool expected)
    {
        Assert.Equal(expected, PlatformAccountChangeDecision.NeedsGrant(change));
    }

    [Fact]
    public void AMissingGrantIsReportedBeforeAnythingElse()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.RevokeAdministrator, grantProvided: false, targetFound: false, versionCurrent: false, isSelf: true);

        Assert.Equal(PlatformAccountChangeOutcome.GrantRequired, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void AMissingTargetIsReportedBeforeTheVersion()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.Block, targetFound: false, versionCurrent: false);

        Assert.Equal(PlatformAccountChangeOutcome.AccountNotFound, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void AStaleVersionIsReportedBeforeSelf()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.Block, versionCurrent: false, isSelf: true);

        Assert.Equal(PlatformAccountChangeOutcome.VersionMismatch, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void SelfIsReportedBeforeAStatusThatDoesNotFit()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.GrantAdministrator, statusFits: false, isSelf: true);

        Assert.Equal(PlatformAccountChangeOutcome.Self, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void AStatusThatDoesNotFitIsAVersionMismatch()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.Unblock, statusFits: false);

        Assert.Equal(PlatformAccountChangeOutcome.VersionMismatch, PlatformAccountChangeDecision.Decide(facts));
    }

    [Theory]
    [InlineData(PlatformAccountChange.Block)]
    [InlineData(PlatformAccountChange.RevokeAdministrator)]
    public void LosingTheLastActiveAdministratorIsRefused(PlatformAccountChange change)
    {
        PlatformAccountChangeFacts facts = Facts(change, targetIsActiveAdministrator: true, otherActiveAdministratorExists: false);

        Assert.Equal(PlatformAccountChangeOutcome.LastPlatformAdministrator, PlatformAccountChangeDecision.Decide(facts));
    }

    [Theory]
    [InlineData(PlatformAccountChange.Block)]
    [InlineData(PlatformAccountChange.RevokeAdministrator)]
    public void LosingAnAdministratorIsAllowedWhenAnotherActiveOneRemains(PlatformAccountChange change)
    {
        PlatformAccountChangeFacts facts = Facts(change, targetIsActiveAdministrator: true, otherActiveAdministratorExists: true);

        Assert.Equal(PlatformAccountChangeOutcome.Succeeded, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void BlockingAnAccountThatIsNotAnAdministratorNeverTripsTheLastAdministratorRule()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.Block, targetIsActiveAdministrator: false, otherActiveAdministratorExists: false);

        Assert.Equal(PlatformAccountChangeOutcome.Succeeded, PlatformAccountChangeDecision.Decide(facts));
    }

    [Theory]
    [InlineData(PlatformAccountChange.GrantAdministrator)]
    [InlineData(PlatformAccountChange.RevokeAdministrator)]
    public void AnUnusableGrantIsReportedLast(PlatformAccountChange change)
    {
        PlatformAccountChangeFacts facts = Facts(change, grantUsable: false);

        Assert.Equal(PlatformAccountChangeOutcome.GrantInvalid, PlatformAccountChangeDecision.Decide(facts));
    }

    [Fact]
    public void TheLastAdministratorRuleComesBeforeTheGrantCheck()
    {
        PlatformAccountChangeFacts facts = Facts(PlatformAccountChange.RevokeAdministrator, targetIsActiveAdministrator: true, otherActiveAdministratorExists: false, grantUsable: false);

        Assert.Equal(PlatformAccountChangeOutcome.LastPlatformAdministrator, PlatformAccountChangeDecision.Decide(facts));
    }

    private static PlatformAccountChangeFacts Facts(
        PlatformAccountChange change,
        bool grantProvided = true,
        bool targetFound = true,
        bool versionCurrent = true,
        bool statusFits = true,
        bool isSelf = false,
        bool targetIsActiveAdministrator = false,
        bool otherActiveAdministratorExists = true,
        bool grantUsable = true)
    {
        return new PlatformAccountChangeFacts(change, grantProvided, targetFound, versionCurrent, statusFits, isSelf, targetIsActiveAdministrator, otherActiveAdministratorExists, grantUsable);
    }
}