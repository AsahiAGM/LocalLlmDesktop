using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace LocalLlmDesktop.Services;

public sealed class VoiceInputService : IVoiceInputService
{
    private readonly IAudioRecorder _audioRecorder;
    private readonly IWhisperService _whisperService;

    public VoiceInputService(
        IAudioRecorder audioRecorder,
        IWhisperService whisperService)
    {
        ArgumentNullException.ThrowIfNull(audioRecorder);
        ArgumentNullException.ThrowIfNull(whisperService);

        _audioRecorder = audioRecorder;
        _whisperService = whisperService;
    }

    public async Task RunAsync(
        Func<string, CancellationToken, Task> onTranscription,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onTranscription);

        while (!cancellationToken.IsCancellationRequested)
        {
            string? audioFilePath = null;

            try
            {
                audioFilePath = await _audioRecorder
                    .RecordUntilSilenceAsync(cancellationToken);

                var transcription = await _whisperService
                    .TranscribeAsync(
                        audioFilePath,
                        cancellationToken);

                if (!string.IsNullOrWhiteSpace(transcription))
                {
                    await onTranscription(
                        transcription,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            finally
            {
                TryDeleteFile(audioFilePath);
            }
        }
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Temporary file cleanup is best-effort.
        }
    }
}