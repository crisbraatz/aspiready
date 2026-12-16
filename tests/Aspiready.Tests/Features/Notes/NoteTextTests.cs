using Aspiready.Core.Features.Notes;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Unit")]
public sealed class NoteTextTests
{
    [Fact]
    public void TitleIsTrimmed()
    {
        Assert.Equal("Plan", NoteText.CleanTitle("  Plan\t "));
    }

    [Fact]
    public void BodyNormalizesLineBreaksAndTrimsTrailingWhitespaceOnly()
    {
        Assert.Equal("  one\ntwo\n\nthree", NoteText.CleanBody("  one\r\ntwo\r\rthree \n\t "));
    }

    [Fact]
    public void SearchIsTrimmedAndNullBecomesEmpty()
    {
        Assert.Equal("plan", NoteText.CleanSearch("  plan "));
        Assert.Equal(string.Empty, NoteText.CleanSearch(search: null));
    }

    [Theory]
    [InlineData("a\u0007b", false, true)]
    [InlineData("a\nb", false, true)]
    [InlineData("a\tb", false, true)]
    [InlineData("a\nb\tc", true, false)]
    [InlineData("a\u0000b", true, true)]
    [InlineData("a\u001Fb", true, true)]
    [InlineData("a\u007Fb", true, true)]
    [InlineData("a‮b", true, true)]
    [InlineData("a‪b", false, true)]
    [InlineData("a⁦b", true, true)]
    [InlineData("a⁩b", true, true)]
    [InlineData("Plan 2026 — équipe ✓", false, false)]
    public void ForbiddenCharactersAreControlAndBidirectionalOverrides(string value, bool allowLineBreaks, bool forbidden)
    {
        Assert.Equal(forbidden, NoteText.HasForbiddenCharacter(value, allowLineBreaks));
    }

    [Fact]
    public void ShortBodiesAreTheirOwnExcerptWithWhitespaceCollapsed()
    {
        Assert.Equal("one two three", NoteText.Excerpt("one\n\n two\t three  "));
    }

    [Fact]
    public void LongBodiesAreCutAtTheLimitWithAnEllipsis()
    {
        string excerpt = NoteText.Excerpt(new string('a', 500));

        Assert.Equal(NoteText.ExcerptLength + 1, excerpt.Length);
        Assert.EndsWith("…", excerpt, StringComparison.Ordinal);
    }

    [Fact]
    public void ExcerptNeverSplitsASurrogatePair()
    {
        string body = new string('a', NoteText.ExcerptLength - 1) + "😀" + new string('b', 20);

        string excerpt = NoteText.Excerpt(body);

        Assert.Equal(new string('a', NoteText.ExcerptLength - 1) + "…", excerpt);
    }

    [Fact]
    public void ABodyOfExactlyTheLimitIsNotCut()
    {
        string body = new('a', NoteText.ExcerptLength);

        Assert.Equal(body, NoteText.Excerpt(body));
    }
}