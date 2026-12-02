using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed class SessionOptionsValidator : IValidateOptions<SessionOptions>
{
    public ValidateOptionsResult Validate(string? name, SessionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (options.IdleTimeout <= TimeSpan.Zero)
        {
            failures.Add("Sessions__IdleTimeout must be greater than zero.");
        }

        if (options.AbsoluteLifetime < options.IdleTimeout)
        {
            failures.Add("Sessions__AbsoluteLifetime must be greater than or equal to Sessions__IdleTimeout.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}