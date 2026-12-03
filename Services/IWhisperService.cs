using System;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IWhisperService : IDisposable
{
    Task<string> TranscribeAsync(
        string audioFilePath,
        CancellationToken cancellationToken);
}