using Aspiready.Core.Features.Organizations;

using FluentValidation;

namespace Aspiready.Tests.Features.Organizations;

[Trait("Category", "Unit")]
public sealed class OrganizationNameTests
{
    [Theory]
    [InlineData("  Acme  ", "Acme")]
    [InlineData("Acme    Learning \t Center", "Acme Learning Center")]
    [InlineData("Acme\r\nLearning", "Acme Learning")]
    public void CleanTrimsAndCollapsesWhitespaceRuns(string name, string expected)
    {
        Assert.Equal(expected, OrganizationName.Clean(name));
    }

    [Fact]
    public void NormalizeIgnoresCaseSpacingAndUnicodeComposition()
    {
        string composed = "Escola Água";
        string decomposed = "  ESCOLA   ÁGUA ";

        Assert.Equal(OrganizationName.Normalize(composed), OrganizationName.Normalize(decomposed));
    }

    [Fact]
    public void NormalizeKeepsDifferentNamesApart()
    {
        Assert.NotEqual(OrganizationName.Normalize("Acme"), OrganizationName.Normalize("Acme Two"), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("", OrganizationNameRules.RequiredCode)]
    [InlineData("   ", OrganizationNameRules.RequiredCode)]
    public void BlankNamesFailWithTheRequiredCode(string name, string code)
    {
        Assert.Equal(code, Validate(name));
    }

    [Fact]
    public void NamesAboveTheLimitFailAfterCleaning()
    {
        Assert.Equal(OrganizationNameRules.TooLongCode, Validate(new string('a', OrganizationName.MaxLength + 1)));
        Assert.Null(Validate(new string('a', OrganizationName.MaxLength)));
        Assert.Null(Validate("  " + new string('a', OrganizationName.MaxLength) + "  "));
        Assert.Null(Validate(string.Join("  ", Enumerable.Repeat("a", 50))));
    }

    [Theory]
    [InlineData("Acme\u0000Ltd")]
    [InlineData("Acme\u0007Ltd")]
    [InlineData("Acme\tLtd")]
    [InlineData("Acme\nLtd")]
    [InlineData("Acme\rLtd")]
    [InlineData("Acme\r\nLtd")]
    [InlineData("Acme\u001BLtd")]
    [InlineData("Acme\u007FLtd")]
    [InlineData("Acme\u0085Ltd")]
    [InlineData("Acme\u009FLtd")]
    [InlineData("Acme\u061CLtd")]
    [InlineData("Acme\u200ELtd")]
    [InlineData("Acme\u200FLtd")]
    [InlineData("Acme\u202ALtd")]
    [InlineData("Acme\u202BLtd")]
    [InlineData("Acme\u202CLtd")]
    [InlineData("Acme\u202DLtd")]
    [InlineData("Acme\u202ELtd")]
    [InlineData("Acme\u2066Ltd")]
    [InlineData("Acme\u2067Ltd")]
    [InlineData("Acme\u2068Ltd")]
    [InlineData("Acme\u2069Ltd")]
    [InlineData("\u202E")]
    public void NamesWithControlOrBidirectionalCharactersFailWithTheInvalidCode(string name)
    {
        Assert.True(OrganizationName.HasForbiddenCharacter(name));
        Assert.Equal(OrganizationNameRules.InvalidCode, Validate(name));
    }

    [Theory]
    [InlineData("Acme Learning")]
    [InlineData("Escola Água — São Paulo")]
    [InlineData("東京株式会社")]
    [InlineData("שלום בע\"מ")]
    [InlineData("شركة النور")]
    public void ValidInternationalNamesPassWithoutForbiddenCharacters(string name)
    {
        Assert.False(OrganizationName.HasForbiddenCharacter(name));
        Assert.Null(Validate(name));
    }

    private static string? Validate(string name)
    {
        InlineValidator<Holder> validator = [];
        _ = validator.RuleFor(holder => holder.Name).MustBeOrganizationName();

        return validator.Validate(new Holder(name)).Errors.FirstOrDefault()?.ErrorCode;
    }

    private sealed record Holder(string Name);
}