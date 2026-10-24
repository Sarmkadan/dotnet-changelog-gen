using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DotnetChangelogGen.DependencyInjection;

/// <summary>
/// Registers the changelog generator pipeline with an <see cref="IServiceCollection"/>.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IChangelogGenerator"/> and its default pipeline components, and binds <see cref="ChangelogOptions"/>.
    /// </summary>
    /// <param name="services">The service collection to add the registrations to.</param>
    /// <param name="configure">Optional callback that configures the <see cref="ChangelogOptions"/> instance exposed through <c>IOptions&lt;ChangelogOptions&gt;</c>.</param>
    /// <returns>The same <paramref name="services"/> instance, so calls can be chained.</returns>
    /// <remarks>
    /// Every registration uses <c>TryAdd</c>, so a service registered earlier (for example a custom <see cref="ICommitSource"/>)
    /// takes precedence over the default. Register your own implementations before calling this method.
    /// An optional <see cref="IPullRequestProvider"/> is resolved when the generator is created; none is registered by this method.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddChangelogGenerator(
        this IServiceCollection services,
        Action<ChangelogOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ICommitSource, GitCommitSource>();
        services.TryAddSingleton<IConventionalCommitParser, ConventionalCommitParser>();
        services.TryAddSingleton<IChangelogRenderer, MarkdownChangelogRenderer>();
        services.TryAddSingleton<IChangelogGenerator>(sp => new ChangelogGenerator(
            sp.GetRequiredService<ICommitSource>(),
            sp.GetRequiredService<IConventionalCommitParser>(),
            sp.GetRequiredService<IChangelogRenderer>(),
            sp.GetService<IPullRequestProvider>()));

        services.AddOptions<ChangelogOptions>();
        if (configure != null)
        {
            services.Configure(configure);
        }

        return services;
    }

    /// <summary>
    /// Registers a GitHub-backed <see cref="IPullRequestProvider"/> as a singleton.
    /// </summary>
    /// <param name="services">The service collection to add the registration to.</param>
    /// <param name="owner">Repository owner (user or organization).</param>
    /// <param name="repository">Repository name.</param>
    /// <param name="token">Optional bearer token for the GitHub REST API. Anonymous requests are subject to much lower rate limits.</param>
    /// <returns>The same <paramref name="services"/> instance, so calls can be chained.</returns>
    /// <remarks>
    /// This is a simple default: it creates one <see cref="HttpClient"/> for the lifetime of the singleton and never disposes it.
    /// Use <c>IHttpClientFactory</c> or your own registration if you need custom handlers, retries or lifetimes.
    /// The registration uses <c>TryAdd</c>, so an <see cref="IPullRequestProvider"/> you registered first is kept.
    /// Owner and repository are validated when the provider is first resolved, not when this method is called.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddGitHubPullRequests(
        this IServiceCollection services,
        string owner,
        string repository,
        string? token = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IPullRequestProvider>(_ => new GitHubPullRequestProvider(new HttpClient(), owner, repository, token));

        return services;
    }
}
