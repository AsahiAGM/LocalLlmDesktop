using System;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IVoiceInputService
{
    Task RunAsync(
        Func<string, CancellationToken, Task> onTranscription,
        CancellationToken cancellationToken);
}