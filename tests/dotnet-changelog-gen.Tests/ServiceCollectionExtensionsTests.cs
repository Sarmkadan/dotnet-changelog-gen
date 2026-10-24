using DotnetChangelogGen.DependencyInjection;
using DotnetChangelogGen.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DotnetChangelogGen.Tests;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddChangelogGenerator_ResolvesIChangelogGenerator()
    {
        using var provider = new ServiceCollection()
            .AddChangelogGenerator()
            .BuildServiceProvider();

        var generator = provider.GetRequiredService<IChangelogGenerator>();

        Assert.IsType<ChangelogGenerator>(generator);
    }

    [Fact]
    public void AddChangelogGenerator_PreRegisteredCommitSource_WinsOverDefault()
    {
        var custom = new InMemoryCommitSource(Array.Empty<RawCommit>());

        using var provider = new ServiceCollection()
            .AddSingleton<ICommitSource>(custom)
            .AddChangelogGenerator()
            .BuildServiceProvider();

        Assert.Same(custom, provider.GetRequiredService<ICommitSource>());
    }

    [Fact]
    public void AddChangelogGenerator_ConfigureCallback_IsAppliedToOptions()
    {
        using var provider = new ServiceCollection()
            .AddChangelogGenerator(options => options.Version = "9.9.9")
            .BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<ChangelogOptions>>().Value;

        Assert.Equal("9.9.9", options.Version);
    }

    [Fact]
    public void AddChangelogGenerator_NullServices_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddChangelogGenerator());

        Assert.Equal("services", ex.ParamName);
    }

    [Fact]
    public void AddGitHubPullRequests_PreRegisteredProvider_WinsOverDefault()
    {
        var custom = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo>());

        using var provider = new ServiceCollection()
            .AddSingleton<IPullRequestProvider>(custom)
            .AddGitHubPullRequests("dotnet", "runtime")
            .BuildServiceProvider();

        Assert.Same(custom, provider.GetRequiredService<IPullRequestProvider>());
    }
}
