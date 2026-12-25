using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using J365.CatalogBuilder;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the daily database waits when GitHub asks it to ("429 Too Many Requests" ended three of its runs).</summary>
public class Release320CatalogSourceTests
{
    private const string Url = "https://source.example/master.tar.gz";

    /// <summary>A server that gives these answers, one per request (the last one again and again).</summary>
    private sealed class Answers : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage>[] _answers;
        public int Asked { get; private set; }
        public Answers(params Func<HttpResponseMessage>[] answers) => _answers = answers;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_answers[Math.Min(Asked++, _answers.Length - 1)]());
    }

    private static Func<HttpResponseMessage> Status(int code, TimeSpan? wait = null) => () =>
    {
        var r = new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent("body " + code) };
        if (wait != null) r.Headers.RetryAfter = new RetryConditionHeaderValue(wait.Value);
        return r;
    };

    private readonly List<TimeSpan> _waits = new List<TimeSpan>();
    private readonly List<string> _log = new List<string>();

    private Task<Stream> Open(Answers server) => SourceDownload.OpenAsync(new HttpClient(server), Url, _log.Add, t => { _waits.Add(t); return Task.CompletedTask; });

    [Fact]
    public async Task A_busy_server_is_asked_again_after_the_time_it_says()
    {
        var server = new Answers(Status(429, TimeSpan.FromSeconds(95)), Status(503), () => throw new HttpRequestException("The connection was reset."), Status(200));
        using var reader = new StreamReader(await Open(server));
        Assert.Equal("body 200", await reader.ReadToEndAsync());
        Assert.Equal(4, server.Asked);
        // What the server asks for when it is longer than the wait of that attempt; the waits grow.
        Assert.Equal(new[] { TimeSpan.FromSeconds(95), SourceDownload.Waits[1], SourceDownload.Waits[2] }, _waits);
        Assert.True(SourceDownload.Waits[0] < SourceDownload.Waits[1] && SourceDownload.Waits[1] < SourceDownload.Waits[2]);
        Assert.Contains("HTTP 429", _log[0]);
        Assert.Contains("The connection was reset.", _log[2]);
    }

    [Fact]
    public async Task A_server_that_never_gives_it_ends_with_the_reason()
    {
        var server = new Answers(Status(429, TimeSpan.FromHours(3)));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => Open(server));
        Assert.Contains("HTTP 429", ex.Message);
        Assert.Contains(Url, ex.Message);
        Assert.Equal(SourceDownload.Waits.Length + 1, server.Asked);
        Assert.All(_waits, t => Assert.True(t <= SourceDownload.LongestWait)); // three hours would outlive the job
    }

    [Theory]
    [InlineData(404)]
    [InlineData(403)]
    public async Task An_answer_that_waiting_does_not_change_is_not_asked_again(int code)
    {
        var server = new Answers(Status(code));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => Open(server));
        Assert.Contains("HTTP " + code, ex.Message);
        Assert.Equal((1, 0), (server.Asked, _waits.Count));
    }
}
