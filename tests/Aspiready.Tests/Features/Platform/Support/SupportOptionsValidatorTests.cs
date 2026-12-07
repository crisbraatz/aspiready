using Aspiready.Core.Features.Platform.Support;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Platform.Support;

[Trait("Category", "Unit")]
public sealed class SupportOptionsValidatorTests
{
    private readonly SupportOptionsValidator _validator = new();

    [Fact]
    public void NothingConfiguredIsValid()
    {
        Assert.True(_validator.Validate(name: null, new SupportOptions()).Succeeded);
    }

    [Fact]
    public void BlankValuesCountAsNotConfigured()
    {
        SupportOptions options = new() { Email = "  ", Link = string.Empty };
        options.Message["en"] = string.Empty;

        Assert.True(_validator.Validate(name: null, options).Succeeded);
    }

    [Fact]
    public void ValidValuesAreAccepted()
    {
        SupportOptions options = new() { Email = "support@example.test", Link = "https://help.example.test/contact?topic=access" };
        options.Message["en"] = new string('a', SupportOptions.MessageMaxLength);
        options.Message["pt-BR"] = "Ola";
        options.Message["es"] = "Hola";

        Assert.True(_validator.Validate(name: null, options).Succeeded);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Support Team <support@example.test>")]
    [InlineData("a@b@example.test")]
    public void AnInvalidEmailIsReportedByKeyAndNeverByValue(string email)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new SupportOptions { Email = email });

        Assert.False(result.Succeeded);
        string failure = Assert.Single(result.Failures!);
        Assert.Contains("Support__Email", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(email, failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("help.example.test/contact")]
    [InlineData("/contact")]
    [InlineData("ftp://help.example.test/contact")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:support@example.test")]
    public void ALinkThatIsNotAnAbsoluteWebAddressIsReportedByKeyAndNeverByValue(string link)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new SupportOptions { Link = link });

        Assert.False(result.Succeeded);
        string failure = Assert.Single(result.Failures!);
        Assert.Contains("Support__Url", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(link, failure, StringComparison.Ordinal);
    }

    [Fact]
    public void AMessageOverTheLimitIsReportedByLanguage()
    {
        SupportOptions options = new();
        string text = new('x', SupportOptions.MessageMaxLength + 1);
        options.Message["pt-BR"] = text;

        ValidateOptionsResult result = _validator.Validate(name: null, options);

        Assert.False(result.Succeeded);
        string failure = Assert.Single(result.Failures!);
        Assert.Contains("Support__Message__pt-BR", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(text, failure, StringComparison.Ordinal);
    }

    [Fact]
    public void AMessageForAnUnsupportedLanguageIsReported()
    {
        SupportOptions options = new();
        options.Message["fr"] = "Bonjour";

        ValidateOptionsResult result = _validator.Validate(name: null, options);

        Assert.False(result.Succeeded);
        string failure = Assert.Single(result.Failures!);
        Assert.Contains("Support__Message__fr", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("Bonjour", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurationKeysBindToTheOptions()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Support:Email"] = "support@example.test",
                ["Support:Url"] = "https://help.example.test",
                ["Support:Message:pt-BR"] = "Ola",
                ["Support:Message:es"] = "Hola",
            })
            .Build();
        SupportOptions options = new();

        configuration.GetSection(SupportOptions.SectionName).Bind(options);

        Assert.Equal("support@example.test", options.Email);
        Assert.Equal("https://help.example.test", options.Link);
        Assert.Equal("Ola", options.Message["pt-BR"]);
        Assert.Equal("Hola", options.Message["ES"]);
        Assert.Equal(2, options.Message.Count);
    }
}