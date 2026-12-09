using Aspiready.Core.Common.Paging;

namespace Aspiready.Tests.Common.Paging;

public sealed class ListPagingTests
{
    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(1, 0, 1)]
    [InlineData(5, 0, 1)]
    [InlineData(0, 100, 1)]
    [InlineData(-3, 100, 1)]
    [InlineData(3, 40, 2)]
    [InlineData(2, 40, 2)]
    [InlineData(3, 41, 3)]
    [InlineData(9, 21, 2)]
    [InlineData(int.MaxValue, 1, 1)]
    public void APageIsClampedBetweenTheFirstAndTheLast(int page, int total, int expected)
    {
        Assert.Equal(expected, ListPaging.ClampToLastPage(page, total));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void EveryListHoldsTwentyItemsPerPage()
    {
        Assert.Equal(20, ListPaging.PageSize);
    }
}