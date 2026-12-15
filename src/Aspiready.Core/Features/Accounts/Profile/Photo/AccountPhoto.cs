namespace Aspiready.Core.Features.Accounts.Profile.Photo;

public static class AccountPhoto
{
    public static string ObjectKey(Guid accountId, Guid objectId)
    {
        return $"accounts/{accountId:N}/photo/{objectId:N}";
    }
}