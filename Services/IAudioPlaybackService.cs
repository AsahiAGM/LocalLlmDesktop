using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IAudioPlaybackService
{
    Task PlayAsync(
        byte[] audioData,
        CancellationToken cancellationToken = default);
}