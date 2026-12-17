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

    private static string? Validate(string name)
    {
        InlineValidator<Holder> validator = [];
        _ = validator.RuleFor(holder => holder.Name).MustBeOrganizationName();

        return validator.Validate(new Holder(name)).Errors.FirstOrDefault()?.ErrorCode;
    }

    private sealed record Holder(string Name);
}