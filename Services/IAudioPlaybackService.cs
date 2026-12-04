
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IAudioPlaybackService
{
    Task PlayAsync(
        Stream audioStream,
        CancellationToken cancellationToken = default);
}
