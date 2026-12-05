using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

public sealed class VoiceInputService : IVoiceInputService
{
    private readonly IAudioRecorder _audioRecorder;
    private readonly IWhisperService _whisperService;
    private readonly ILogger<VoiceInputService>? _logger;
    private readonly Action<string?> _deleteAudioFile;

    public VoiceInputService(
        IAudioRecorder audioRecorder,
        IWhisperService whisperService,
        ILogger<VoiceInputService>? logger = null)
        : this(audioRecorder, whisperService, logger, TryDeleteFile)
    {
    }

    internal VoiceInputService(
        IAudioRecorder audioRecorder,
        IWhisperService whisperService,
        ILogger<VoiceInputService>? logger,
        Action<string?> deleteAudioFile)
    {
        ArgumentNullException.ThrowIfNull(audioRecorder);
        ArgumentNullException.ThrowIfNull(whisperService);
        ArgumentNullException.ThrowIfNull(deleteAudioFile);

        _audioRecorder = audioRecorder;
        _whisperService = whisperService;
        _logger = logger;
        _deleteAudioFile = deleteAudioFile;
    }

    public async Task RunAsync(
    Func<string, CancellationToken, Task> onTranscription,
    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onTranscription);

        _logger?.LogInformation("Voice input started.");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? audioFilePath = null;

                try
                {
                    var recordingStopwatch = Stopwatch.StartNew();

                    _logger?.LogInformation(
                        "Audio recording started.");
                        
                    var recordingResult = await _audioRecorder
                        .RecordUntilSilenceAsync(cancellationToken);

                    audioFilePath = recordingResult.AudioFilePath;

                    recordingStopwatch.Stop();

                    _logger?.LogInformation(
                        "Audio recording completed. ElapsedMs: {ElapsedMilliseconds}",
                        recordingStopwatch.ElapsedMilliseconds);

                    if (!recordingResult.HasSpeech)
                    {
                        _logger?.LogInformation(
                            "No speech detected. Skipping transcription.");

                        continue;
                    }

                    var transcription = await _whisperService
                        .TranscribeAsync(
                            audioFilePath,
                            cancellationToken);

                    if (!string.IsNullOrWhiteSpace(transcription))
                    {
                        _logger?.LogInformation(
                            "Transcription received. CharacterCount: {CharacterCount}",
                            transcription.Length);

                        var callbackStopwatch = Stopwatch.StartNew();

                        _logger?.LogInformation(
                            "Transcription callback started.");

                        await onTranscription(
                            transcription,
                            cancellationToken);

                        callbackStopwatch.Stop();

                        _logger?.LogInformation(
                            "Transcription callback completed. ElapsedMs: {ElapsedMilliseconds}",
                            callbackStopwatch.ElapsedMilliseconds);
                    }
                    else
                    {
                        _logger?.LogInformation(
                            "Transcription returned empty text.");
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    _logger?.LogInformation(
                        "Voice input operation canceled.");

                    break;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(
                        ex,
                        "Voice input operation failed.");

                    throw;
                }
                finally
                {
                    _deleteAudioFile(audioFilePath);
                }
            }
        }
        finally
        {
            _logger?.LogInformation("Voice input stopped.");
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