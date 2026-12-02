using Aspiready.Worker.Email;

using MailKit.Security;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Worker.Email;

[Trait("Category", "Unit")]
public sealed class SmtpOptionsValidatorTests
{
    [Theory]
    [InlineData("Production", SecureSocketOptions.StartTls, true)]
    [InlineData("Production", SecureSocketOptions.SslOnConnect, true)]
    [InlineData("Production", SecureSocketOptions.None, false)]
    [InlineData("Production", SecureSocketOptions.StartTlsWhenAvailable, false)]
    [InlineData("Development", SecureSocketOptions.None, true)]
    [InlineData("Development", SecureSocketOptions.StartTlsWhenAvailable, false)]
    public void SecurityModeIsRestrictedOutsideDevelopment(string environment, SecureSocketOptions security, bool expectedValid)
    {
        SmtpOptionsValidator validator = new(new TestEnvironment(environment));

        ValidateOptionsResult result = validator.Validate(name: null, Valid(security));

        Assert.Equal(expectedValid, result.Succeeded);
    }

    [Fact]
    public void MissingHostAndInvalidSenderAreReportedByKey()
    {
        SmtpOptionsValidator validator = new(new TestEnvironment("Production"));
        SmtpOptions options = Valid(SecureSocketOptions.StartTls);
        options.Host = string.Empty;
        options.FromAddress = "nope";

        ValidateOptionsResult result = validator.Validate(name: null, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Smtp__Host", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("Smtp__FromAddress", StringComparison.Ordinal));
    }

    private static SmtpOptions Valid(SecureSocketOptions security)
    {
        return new SmtpOptions { Host = "smtp.example.test", Port = 587, SecureSocketOptions = security, FromAddress = "no-reply@example.test" };
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = string.Empty;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}