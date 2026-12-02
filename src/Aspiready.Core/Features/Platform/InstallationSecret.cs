namespace Aspiready.Core.Features.Platform;

public sealed class InstallationSecret
{
    public const int SingleRowId = 1;

    public const int KeyByteLength = 32;

    public int Id { get; set; } = SingleRowId;

    public string Key { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}