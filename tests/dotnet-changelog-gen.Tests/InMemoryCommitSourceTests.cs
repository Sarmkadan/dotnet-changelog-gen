using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class InMemoryCommitSourceTests
{
    private static readonly RawCommit C1 = Commit("1111111aaaa", 1);
    private static readonly RawCommit C2 = Commit("2222222bbbb", 2);
    private static readonly RawCommit C3 = Commit("3333333cccc", 3);
    private static readonly RawCommit C4 = Commit("4444444dddd", 4);

    [Fact]
    public async Task GetCommitsAsync_NullFromRefAndHead_ReturnsAllNewestFirst()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", null, "HEAD");

        Assert.Equal(["4444444dddd", "3333333cccc", "2222222bbbb", "1111111aaaa"], Shas(result));
    }

    [Fact]
    public async Task GetCommitsAsync_NullFromRefWithToRef_ReturnsToRefAndOlder()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", null, "3333333");

        Assert.Equal(["3333333cccc", "2222222bbbb", "1111111aaaa"], Shas(result));
    }

    [Fact]
    public async Task GetCommitsAsync_FromAndHead_ReturnsNewerThanFromExclusive()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", "2222222", "HEAD");

        Assert.Equal(["4444444dddd", "3333333cccc"], Shas(result));
    }

    [Fact]
    public async Task GetCommitsAsync_FromAndTo_ReturnsHalfOpenRange()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", "1111111", "3333333");

        Assert.Equal(["3333333cccc", "2222222bbbb"], Shas(result));
    }

    [Fact]
    public async Task GetCommitsAsync_ToOlderThanFrom_ReturnsEmpty()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", "3333333", "1111111");

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetCommitsAsync_UnknownFromRef_ThrowsArgumentException()
    {
        var source = CreateSource();

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => source.GetCommitsAsync("ignored", "9999999", "HEAD"));

        Assert.Equal("fromRef", ex.ParamName);
    }

    [Fact]
    public async Task GetCommitsAsync_AmbiguousPrefix_ThrowsInvalidOperation()
    {
        var source = new InMemoryCommitSource([
            Commit("abc1111", 1),
            Commit("abc2222", 2),
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => source.GetCommitsAsync("ignored", "abc", "HEAD"));
    }

    [Fact]
    public async Task GetCommitsAsync_ExactShaBeatsLongerShaWithSamePrefix()
    {
        var source = new InMemoryCommitSource([
            Commit("abc", 1),
            Commit("abcdef", 2),
        ]);

        var result = await source.GetCommitsAsync("ignored", "abc", "HEAD");

        Assert.Equal(["abcdef"], Shas(result));
    }

    [Fact]
    public async Task GetCommitsAsync_PrefixIsCaseInsensitive()
    {
        var source = CreateSource();

        var result = await source.GetCommitsAsync("ignored", "2222222B", "HEAD");

        Assert.Equal(["4444444dddd", "3333333cccc"], Shas(result));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetCommitsAsync_EmptyFromRef_ThrowsArgumentException(string fromRef)
    {
        var source = CreateSource();

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => source.GetCommitsAsync("ignored", fromRef, "HEAD"));

        Assert.Equal("fromRef", ex.ParamName);
    }

    [Fact]
    public async Task GetCommitsAsync_CancelledToken_Throws()
    {
        var source = CreateSource();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.GetCommitsAsync("ignored", null, "HEAD", cts.Token));
    }

    [Fact]
    public async Task GetCommitsAsync_ReturnedList_IsACopy()
    {
        var source = CreateSource();

        var first = (List<RawCommit>)await source.GetCommitsAsync("ignored", null, "HEAD");
        first.Clear();

        var second = await source.GetCommitsAsync("ignored", null, "HEAD");

        Assert.Equal(4, second.Count);
    }

    private static InMemoryCommitSource CreateSource()
    {
        // Passed in shuffled order; the source must sort them newest-first.
        return new InMemoryCommitSource([C2, C4, C1, C3]);
    }

    private static RawCommit Commit(string sha, int day)
    {
        return new RawCommit(
            sha,
            $"feat: change {sha}",
            "Test Author",
            new DateTimeOffset(2026, 1, day, 0, 0, 0, TimeSpan.Zero));
    }

    private static string[] Shas(IEnumerable<RawCommit> commits)
    {
        return commits.Select(commit => commit.Sha).ToArray();
    }
}
