namespace Aspiready.Core.Features.Organizations.Members;

public static class MemberPaging
{
    public const int PageSize = 20;

    public const int LastPage = int.MaxValue / PageSize;

    public static int NormalizePage(int page)
    {
        return Math.Clamp(page, 1, LastPage);
    }
}