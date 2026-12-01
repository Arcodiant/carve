using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Carve.Server.Tests;

/// <summary>T-242: the background check of GitHub's tags, against a stub of GitHub; no test here reaches the network.</summary>
[Trait("Tier", "unit")]
public class UpdateCheckTests
{
    private const string Newer = """[{"name":"v0.20.0"},{"name":"v0.21.0"},{"name":"latest"}]""";
    private const string Notice = "carve 0.21.0 is available (this is 0.20.0). Update the checkout or the published copy; what changed is in docs/changelog.";

    [Fact]
    public void The_highest_vXYZ_tag_wins_from_an_unsorted_list_and_other_forms_are_ignored() =>
        Assert.Equal("0.20.0", UpdateCheck.Latest(["v0.9.0", "v0.20.0", "v0.3.1", "latest", "v0.21.0-rc.1", "0.30.0", "v1.0", "v0.10.2", null, "V0.99.0"]));

    [Fact]
    public void No_matching_tag_is_null() => Assert.Null(UpdateCheck.Latest(["latest", "v1", "release-2"]));

    [Theory]
    [InlineData("0.21.0", "0.20.0", true)]
    [InlineData("0.20.0", "0.20.0", false)]
    [InlineData("0.19.0", "0.20.0", false)]
    [InlineData("0.20.0", "0.20.1-alpha.0.3", false)]
    [InlineData("0.20.1", "0.20.1-alpha.0.3", true)]
    [InlineData("1.0.0", "0.20.1-alpha.0.3", true)]
    [InlineData("0.0.1", "0.0.0-alpha.0", true)]
    public void A_tag_is_newer_by_semantic_version_precedence(string tag, string running, bool newer) =>
        Assert.Equal(newer, UpdateCheck.IsNewer(tag, running));

    [Fact]
    public async Task A_newer_tag_gives_the_notice_and_the_request_names_only_the_product_and_version()
    {
        var tags = new Tags(HttpStatusCode.OK, Newer);
        var check = new UpdateCheck("carve", "0.20.0", tags);
        await check.RunAsync();

        Assert.Equal(Notice, check.Notice);
        Assert.Equal(UpdateCheck.Tags, tags.Request!.RequestUri);
        Assert.Equal("carve/0.20.0", tags.Request.Headers.UserAgent.ToString());
        Assert.Null(tags.Request.Headers.Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """[{"name":"v0.20.0"}]""")] // equal
    [InlineData(HttpStatusCode.OK, """[{"name":"v0.19.3"}]""")] // older
    [InlineData(HttpStatusCode.OK, """[{"name":"nightly"}]""")] // no tag matches
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, """{"message":"x"}""")]
    [InlineData(HttpStatusCode.Forbidden, Newer)] // the rate limit
    [InlineData(HttpStatusCode.NotFound, Newer)]
    [InlineData(HttpStatusCode.OK, null)] // the request fails
    public async Task Anything_but_a_newer_tag_ends_silently(HttpStatusCode status, string? body)
    {
        var check = new UpdateCheck("carve", "0.20.0", new Tags(status, body));
        await check.RunAsync();
        Assert.Null(check.Notice);
    }

    [Fact]
    public async Task The_notice_is_on_exactly_one_result_the_first_that_is_not_an_error()
    {
        var check = new UpdateCheck("carve", "0.20.0", new Tags(HttpStatusCode.OK, Newer));
        await using var carve = new ToolHarness(update: check);
        await carve.InitializeAsync();
        await check.Running!;

        var error = await carve.CallToolAsync("help", """{"topic":"nonesuch"}""");
        Assert.True(CarveProcess.IsError(error));
        Assert.Equal(1, Blocks(error));

        var first = await carve.CallToolAsync("help", """{"tool":"render"}""");
        Assert.Equal(2, Blocks(first));
        Assert.Equal(Notice, CarveProcess.TextOf(first, 1));

        Assert.Equal(1, Blocks(await carve.CallToolAsync("help", """{"tool":"render"}""")));
    }

    [Fact]
    public async Task Help_ends_with_the_notice_while_a_newer_version_is_known()
    {
        var check = new UpdateCheck("carve", "0.20.0", new Tags(HttpStatusCode.OK, Newer));
        await using var carve = new ToolHarness(update: check);
        await carve.InitializeAsync();
        await check.Running!;

        // The first telling is help's own last line, not a second block; later calls still end with it.
        for (var call = 0; call < 2; call++)
        {
            var help = await carve.CallToolAsync("help", "{}");
            Assert.Equal(1, Blocks(help));
            Assert.EndsWith("\n" + Notice, CarveProcess.TextOf(help));
        }

        Assert.Equal(1, Blocks(await carve.CallToolAsync("help", """{"tool":"render"}""")));
    }

    [Fact]
    public async Task Help_has_no_notice_when_the_version_is_current()
    {
        var check = new UpdateCheck("carve", "0.21.0", new Tags(HttpStatusCode.OK, Newer));
        await using var carve = new ToolHarness(update: check);
        await carve.InitializeAsync();
        await check.Running!;

        var help = CarveProcess.TextOf(await carve.CallToolAsync("help", "{}"));
        Assert.DoesNotContain("is available", help);
    }

    [Theory]
    [InlineData("--UpdateCheck", "false", null)]
    [InlineData("--UpdateCheck", "False", null)]
    [InlineData(null, null, "false")]
    public async Task UpdateCheck_false_stops_the_fetch_from_the_command_line_or_the_environment(string? flag, string? value, string? environment)
    {
        var tags = new Tags(HttpStatusCode.OK, Newer);
        var check = new UpdateCheck("carve", "0.20.0", tags);
        // The same sources, in the same order, as EngineHost's configuration. Setting the variable here is harmless to
        // other tests: every launcher of a server process sets it to false anyway.
        if (environment is not null) Environment.SetEnvironmentVariable(UpdateCheck.Key, environment);
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .AddCommandLine(flag is null ? [] : [flag, value!])
                .Build();
            await StartAsync(check, configuration);
        }
        finally
        {
            if (environment is not null) Environment.SetEnvironmentVariable(UpdateCheck.Key, null);
        }

        Assert.Null(check.Running);
        Assert.Equal(0, tags.Calls);
    }

    [Fact]
    public async Task Without_the_key_the_check_starts_with_the_host()
    {
        var tags = new Tags(HttpStatusCode.OK, Newer);
        var check = new UpdateCheck("carve", "0.20.0", tags);
        await StartAsync(check, new ConfigurationBuilder().Build());

        await check.Running!;
        Assert.Equal(1, tags.Calls);
        Assert.Equal(Notice, check.Notice);
    }

    private static async Task StartAsync(UpdateCheck check, IConfiguration configuration)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        UpdateCheck.Register(builder.Services, builder.Services.AddMcpServer(), configuration, check);
        using var host = builder.Build();
        await host.StartAsync();
        await host.StopAsync();
    }

    private static int Blocks(JsonElement result) => result.GetProperty("content").GetArrayLength();

    /// <summary>GitHub's tags endpoint: answers <paramref name="body"/> with <paramref name="status"/>, or fails the request when the body is null.</summary>
    private sealed class Tags(HttpStatusCode status, string? body) : HttpMessageHandler
    {
        public int Calls;

        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            Request = request;
            return body is null
                ? throw new HttpRequestException("no route to host")
                : Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
