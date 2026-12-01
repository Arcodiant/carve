using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace Carve.Hosting;

/// <summary>
/// T-242: once per process, in the background, reads the repo's tags on GitHub; when a <c>vX.Y.Z</c> tag is newer than
/// the running version, the next tool result that is not an error carries <see cref="Notice"/> as an extra text block,
/// and carve's <c>help {}</c> ends with it. Any failure ends the check silently, with a line in the log.
/// </summary>
/// <param name="handler">The test seam: what answers the GitHub request; the network when null.</param>
public sealed partial class UpdateCheck(string product, string running, HttpMessageHandler? handler = null)
{
    /// <summary>The configuration key; <c>false</c> turns the check off.</summary>
    public const string Key = "UpdateCheck";

    // shortcut: one page of 100 tags, unsorted by the API; page through the Link header once the repo passes 100 tags.
    public static readonly Uri Tags = new("https://api.github.com/repos/Arcodiant/carve/tags?per_page=100");

    private volatile string? _notice;
    private int _told;

    /// <summary>The line telling the agent a newer version is out; null until the check has found one.</summary>
    public string? Notice => _notice;

    /// <summary>The check under way, once started; null while it has not been (or is turned off).</summary>
    public Task? Running { get; private set; }

    /// <summary>Registers the check, its call-tool filter, and its start with the host unless <c>UpdateCheck</c> is <c>false</c>.</summary>
    public static void Register(IServiceCollection services, IMcpServerBuilder mcp, IConfiguration configuration, UpdateCheck check)
    {
        services.AddSingleton(check);
        mcp.WithRequestFilters(filters => filters.AddCallToolFilter(next => async (request, cancellationToken) =>
            check.Stamp(await next(request, cancellationToken))));
        if (!string.Equals(configuration[Key], "false", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHostedService(provider => new Starter(check, provider.GetService<ILoggerFactory>()?.CreateLogger<UpdateCheck>()));
        }
    }

    /// <summary>Fetches and compares the tags; never throws.</summary>
    public async Task RunAsync(ILogger? log = null)
    {
        log ??= NullLogger.Instance;
        try
        {
            using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            http.Timeout = TimeSpan.FromSeconds(3);
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(product, running));
            using var response = await http.GetAsync(Tags);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                log.LogInformation("update check: GitHub answered {Status}", (int)response.StatusCode);
                return;
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var latest = Latest(json.RootElement.EnumerateArray().Select(t => t.GetProperty("name").GetString()));
            if (latest is null)
            {
                log.LogInformation("update check: no vX.Y.Z tag");
                return;
            }

            if (!IsNewer(latest, running))
            {
                log.LogInformation("update check: {Running} is current (latest tag v{Latest})", running, latest);
                return;
            }

            _notice = $"{product} {latest} is available (this is {running}). Update the checkout or the published copy; what changed is in docs/changelog.";
            log.LogInformation("update check: {Notice}", _notice);
        }
        catch (Exception e)
        {
            log.LogInformation("update check failed: {Message}", e.Message);
        }
    }

    /// <summary>Adds <see cref="Notice"/> to the first result that is not an error, once it is known; every other result passes as it is.</summary>
    public CallToolResult Stamp(CallToolResult result)
    {
        if (_notice is not { } notice || result.IsError == true || Interlocked.Exchange(ref _told, 1) == 1) return result;

        // help {} already ends with it; that counts as the one telling.
        if (!result.Content.OfType<TextContentBlock>().Any(b => b.Text.Contains(notice))) result.Content.Add(new TextContentBlock { Text = notice });
        return result;
    }

    /// <summary>The highest <c>vX.Y.Z</c> tag, without its <c>v</c>; other tags are ignored. Null when none matches.</summary>
    public static string? Latest(IEnumerable<string?> tags) => tags
        .Select(t => t is null ? null : Release().Match(t))
        .Where(m => m is { Success: true })
        .Select(m => new Version(int.Parse(m!.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)))
        .Max()?.ToString(3);

    /// <summary>Semantic-version precedence of a release <paramref name="tag"/> over <paramref name="running"/>, which may be a prerelease.</summary>
    public static bool IsNewer(string tag, string running)
    {
        var dash = running.IndexOf('-');
        var core = Version.Parse(dash < 0 ? running : running[..dash]);
        var release = Version.Parse(tag);
        var compare = release.CompareTo(new Version(core.Major, core.Minor, Math.Max(core.Build, 0)));
        return compare > 0 || (compare == 0 && dash >= 0);
    }

    [GeneratedRegex(@"^v(\d+)\.(\d+)\.(\d+)$")]
    private static partial Regex Release();

    private sealed class Starter(UpdateCheck check, ILogger? log) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            check.Running = Task.Run(() => check.RunAsync(log));
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
