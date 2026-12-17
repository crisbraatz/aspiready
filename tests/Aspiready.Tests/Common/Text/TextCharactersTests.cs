using Aspiready.Core.Common.Text;

namespace Aspiready.Tests.Common.Text;

[Trait("Category", "Unit")]
public sealed class TextCharactersTests
{
    [Theory]
    [InlineData("Acme\u0000Ltd", false, true)]
    [InlineData("Acme\u0007Ltd", false, true)]
    [InlineData("Acme\tLtd", false, true)]
    [InlineData("Acme\nLtd", false, true)]
    [InlineData("Acme\rLtd", false, true)]
    [InlineData("Acme\u001BLtd", false, true)]
    [InlineData("Acme\u007FLtd", false, true)]
    [InlineData("Acme\u0085Ltd", false, true)]
    [InlineData("Acme\u009FLtd", false, true)]
    [InlineData("Acme\n\tLtd", true, false)]
    [InlineData("Acme\rLtd", true, true)]
    [InlineData("Acme\u0000Ltd", true, true)]
    [InlineData("Acme Learning — São Paulo", false, false)]
    public void HasControlCharacterDetectsControlCategories(string value, bool allowLineBreaks, bool expected)
    {
        Assert.Equal(expected, TextCharacters.HasControlCharacter(value, allowLineBreaks));
    }

    [Theory]
    [InlineData("Acme\u202ALtd", true, true)]
    [InlineData("Acme\u202BLtd", true, true)]
    [InlineData("Acme\u202CLtd", true, true)]
    [InlineData("Acme\u202DLtd", true, true)]
    [InlineData("Acme\u202ELtd", true, true)]
    [InlineData("Acme\u2066Ltd", true, true)]
    [InlineData("Acme\u2067Ltd", true, true)]
    [InlineData("Acme\u2068Ltd", true, true)]
    [InlineData("Acme\u2069Ltd", true, true)]
    [InlineData("Acme\u061CLtd", false, true)]
    [InlineData("Acme\u200ELtd", false, true)]
    [InlineData("Acme\u200FLtd", false, true)]
    [InlineData("שלום עולם", false, false)]
    [InlineData("مرحبا بالعالم", false, false)]
    [InlineData("Acme Learning", false, false)]
    public void BidirectionalHelpersDistinguishControlsAndMarks(string value, bool expectedControl, bool expectedCharacter)
    {
        Assert.Equal(expectedControl, TextCharacters.HasBidirectionalControl(value));
        Assert.Equal(expectedCharacter, TextCharacters.HasBidirectionalCharacter(value));
    }
}