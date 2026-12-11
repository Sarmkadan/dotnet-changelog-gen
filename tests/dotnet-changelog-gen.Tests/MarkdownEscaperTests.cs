namespace DotnetChangelogGen.Tests;

public sealed class MarkdownEscaperTests
{
    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("List<T>", @"List\<T\>")]
    [InlineData("*args and **kwargs", @"\*args and \*\*kwargs")]
    [InlineData("snake_case_name", @"snake\_case\_name")]
    [InlineData("[x](http://e)", @"\[x\](http://e)")]
    [InlineData("use `List<T>` here", "use `List<T>` here")]
    [InlineData("a ``code with ` tick`` <b>", "a ``code with ` tick`` \\<b\\>")]
    [InlineData("unclosed ` <b>", "unclosed ` \\<b\\>")]
    [InlineData("a|b\\c", @"a\|b\\c")]
    [InlineData("", "")]
    public void EscapeInline_Cases(string input, string expected)
    {
        Assert.Equal(expected, MarkdownEscaper.EscapeInline(input));
    }

    [Fact]
    public void EscapeInline_NothingToEscape_ReturnsSameInstance()
    {
        const string input = "expose bulk export endpoint (v2) #142 @alice";

        string output = MarkdownEscaper.EscapeInline(input);

        Assert.Same(input, output);
    }
}
