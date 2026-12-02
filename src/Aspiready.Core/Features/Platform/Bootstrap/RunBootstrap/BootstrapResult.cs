namespace Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;

public sealed record BootstrapResult(bool Succeeded, IReadOnlyList<string> Diagnostics)
{
    public static BootstrapResult Success { get; } = new(Succeeded: true, []);

    public static BootstrapResult Failure(IReadOnlyList<string> diagnostics)
    {
        return new BootstrapResult(Succeeded: false, diagnostics);
    }
}