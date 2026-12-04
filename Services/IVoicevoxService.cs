using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public interface IVoicevoxService
{
    Task<VoicevoxAudioStream> SynthesizeAsync(
        string text,
        CancellationToken cancellationToken = default);
}