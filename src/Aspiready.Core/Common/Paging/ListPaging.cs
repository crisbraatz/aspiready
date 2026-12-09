namespace Aspiready.Core.Common.Paging;

public static class ListPaging
{
    public const int PageSize = 20;

    public const int LastPage = int.MaxValue / PageSize;

    public static int NormalizePage(int page)
    {
        return Math.Clamp(page, 1, LastPage);
    }

    public static int ClampToLastPage(int page, int total)
    {
        int lastPage = Math.Max(1, (total + PageSize - 1) / PageSize);

        return Math.Min(NormalizePage(page), lastPage);
    }
}