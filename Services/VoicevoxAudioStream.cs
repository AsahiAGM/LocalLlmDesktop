
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public sealed class VoicevoxAudioStream : IAsyncDisposable
{
    private readonly HttpResponseMessage _response;
    private int _disposed;

    public Stream ContentStream { get; }

    internal VoicevoxAudioStream(
        HttpResponseMessage response,
        Stream contentStream)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(contentStream);

        _response = response;
        ContentStream = contentStream;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            await ContentStream.DisposeAsync()
                .ConfigureAwait(false);
        }
        finally
        {
            _response.Dispose();
        }
    }
}
