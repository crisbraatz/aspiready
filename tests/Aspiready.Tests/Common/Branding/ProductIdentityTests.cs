using Aspiready.Core.Common.Branding;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Worker.Email;

namespace Aspiready.Tests.Common.Branding;

[Trait("Category", "Unit")]
public sealed class ProductIdentityTests
{
    [Theory]
    [InlineData("northwind", "northwind", "northwind", "NORTHWIND", "Northwind", "northwind", "northwind", "Northwind")]
    [InlineData("Acme Portal", "Acme Portal", "acme portal", "ACME PORTAL", "Acme Portal", "acme_portal", "acme-portal", "AcmePortal")]
    [InlineData("my-cool_saas", "my-cool_saas", "my-cool_saas", "MY-COOL_SAAS", "My Cool Saas", "my_cool_saas", "my-cool-saas", "MyCoolSaas")]
    [InlineData("APIHub", "APIHub", "apihub", "APIHUB", "Api Hub", "api_hub", "api-hub", "ApiHub")]
    [InlineData("  Acme   Portal  ", "Acme Portal", "acme portal", "ACME PORTAL", "Acme Portal", "acme_portal", "acme-portal", "AcmePortal")]
    [InlineData("app2Go", "app2Go", "app2go", "APP2GO", "App2 Go", "app2_go", "app2-go", "App2Go")]
    public void FromNameDerivesEveryCasingVariantDeterministically(
        string input,
        string display,
        string lower,
        string upper,
        string title,
        string snakeCase,
        string kebabCase,
        string pascalCase)
    {
        ProductIdentity identity = ProductIdentity.FromName(input);

        Assert.Equal(display, identity.Display, StringComparer.Ordinal);
        Assert.Equal(lower, identity.Lower, StringComparer.Ordinal);
        Assert.Equal(upper, identity.Upper, StringComparer.Ordinal);
        Assert.Equal(title, identity.Title, StringComparer.Ordinal);
        Assert.Equal(snakeCase, identity.SnakeCase, StringComparer.Ordinal);
        Assert.Equal(kebabCase, identity.KebabCase, StringComparer.Ordinal);
        Assert.Equal(pascalCase, identity.PascalCase, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123App")]
    [InlineData("Acme!Portal")]
    [InlineData("Acme@Portal")]
    [InlineData("Acme$Portal")]
    [InlineData("Acme<Portal")]
    [InlineData("Acme\nPortal")]
    [InlineData("Acme\tPortal")]
    [InlineData("---")]
    [InlineData("___")]
    [InlineData("-Acme")]
    [InlineData("_Acme")]
    public void FromNameRejectsInvalidProductNames(string input)
    {
        _ = Assert.Throws<ArgumentException>(() => ProductIdentity.FromName(input));
    }

    [Fact]
    public void FromNameRejectsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(() => ProductIdentity.FromName(null!));
    }

    [Fact]
    public void CurrentLoadsTheEmbeddedIdentityAndSuppliesRuntimeDefaults()
    {
        ProductIdentity current = ProductIdentity.Current;

        Assert.False(string.IsNullOrWhiteSpace(current.Display));
        Assert.Equal(ProductIdentity.FromName(current.Display), current);
        Assert.Equal(current.Display, new TotpOptions().Issuer, StringComparer.Ordinal);
        Assert.Equal(current.Display, new SmtpOptions().FromName, StringComparer.Ordinal);
    }
}