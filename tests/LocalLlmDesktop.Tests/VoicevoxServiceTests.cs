using System.Net;
using System.Text;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class VoicevoxServiceTests
{
    [Fact]
    public async Task SynthesizeAsync_sends_audio_query_and_synthesis_requests()
    {
        const string queryJson =
            """{"accent_phrases":[],"speedScale":1}""";

        var wavData = new byte[] { 82, 73, 70, 70, 1, 2, 3, 4 };

        var requestCount = 0;
        string? synthesisBody = null;

        var handler = new FakeHttpMessageHandler(
            async (request, cancellationToken) =>
            {
                requestCount++;

                Assert.Equal(HttpMethod.Post, request.Method);

                if (requestCount == 1)
                {
                    Assert.Contains(
                        "audio_query?speaker=42&text=",
                        request.RequestUri!.PathAndQuery);

                    Assert.Contains(
                        Uri.EscapeDataString("こんにちは"),
                        request.RequestUri.PathAndQuery);

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            queryJson,
                            Encoding.UTF8,
                            "application/json")
                    };
                }

                Assert.Equal(
                    "/streaming_synthesis",
                    request.RequestUri!.AbsolutePath);

                Assert.Contains(
                    "speaker=42",
                    request.RequestUri.Query);

                Assert.Equal(
                    1,
                    request.RequestUri.Query.Split("speaker=").Length - 1);

                synthesisBody = await request.Content!
                    .ReadAsStringAsync(cancellationToken);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(wavData)
                };
            });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://127.0.0.1:50021/")
        };
        
        var service = new VoicevoxService(
            httpClient,
            speakerId: 42);

        await using var result =
            await service.SynthesizeAsync("こんにちは");

        using var memoryStream = new MemoryStream();

        await result.ContentStream.CopyToAsync(memoryStream);

        Assert.Equal(2, requestCount);
        Assert.Equal(queryJson, synthesisBody);
        Assert.Equal(wavData, memoryStream.ToArray());
    }

    [Fact]
    public async Task SynthesizeAsync_rejects_empty_text()
    {
        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri("http://127.0.0.1:50021/")
        };

        var service = new VoicevoxService(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SynthesizeAsync(" "));
    }

    [Fact]
    public void Constructor_rejects_negative_speaker_id()
    {
        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri("http://127.0.0.1:50021/")
        };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new VoicevoxService(httpClient, -1));
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<
            HttpRequestMessage,
            CancellationToken,
            Task<HttpResponseMessage>> _handler;

        public FakeHttpMessageHandler(
            Func<
                HttpRequestMessage,
                CancellationToken,
                Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return _handler(request, cancellationToken);
        }
    }
}