namespace Aspiready.Core.Features.Accounts.Totp;

public static class TotpKeyFormat
{
    public const int GroupSize = 4;

    public static string Group(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        return string.Join(' ', key.Chunk(GroupSize).Select(group => new string(group)));
    }
}