using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IVoicevoxService
{
    Task<byte[]> SynthesizeAsync(
        string text,
        CancellationToken cancellationToken = default);
}