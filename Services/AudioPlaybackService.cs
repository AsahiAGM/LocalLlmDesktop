using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using NAudio.Wave;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

[SupportedOSPlatform("windows")]
public class AudioPlaybackService : IAudioPlaybackService
{
    private readonly Func<IWavePlayer> _outputFactory;
    private readonly ILogger<AudioPlaybackService>? _logger;

    public AudioPlaybackService(
        ILogger<AudioPlaybackService>? logger = null)
        : this(() => new WaveOut(), logger)
    {
    }

    public AudioPlaybackService(
        Func<IWavePlayer> outputFactory,
        ILogger<AudioPlaybackService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(outputFactory);
        _outputFactory = outputFactory;
        _logger = logger;
    }

    public async Task PlayAsync(
    byte[] audioData,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioData);

        if (audioData.Length == 0)
        {
            throw new ArgumentException(
                "Audio data cannot be empty.",
                nameof(audioData));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var stopwatch = Stopwatch.StartNew();

        _logger?.LogInformation(
            "Audio playback started. AudioBytes: {AudioBytes}",
            audioData.Length);

        try
        {
            using var stream = new MemoryStream(
                audioData,
                writable: false);

            using var reader = new WaveFileReader(stream);
            using var output = _outputFactory();

            var playbackStopped =
                new TaskCompletionSource<Exception?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            output.PlaybackStopped += (_, e) =>
            {
                playbackStopped.TrySetResult(e.Exception);
            };

            output.Init(reader);
            output.Play();

            using var cancellationRegistration =
                cancellationToken.Register(() =>
                {
                    try
                    {
                        output.Stop();
                    }
                    catch (Exception exception)
                    {
                        playbackStopped.TrySetException(
                            new InvalidOperationException(
                                "Failed to stop audio playback.",
                                exception));
                    }
                });

            var playbackError = await playbackStopped.Task
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (playbackError is not null)
            {
                throw new InvalidOperationException(
                    "Audio playback failed.",
                    playbackError);
            }

            stopwatch.Stop();

            _logger?.LogInformation(
                "Audio playback completed. ElapsedMs: {ElapsedMilliseconds}",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            _logger?.LogInformation(
                "Audio playback canceled. ElapsedMs: {ElapsedMilliseconds}",
                stopwatch.ElapsedMilliseconds);

            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger?.LogError(
                ex,
                "Audio playback failed. ElapsedMs: {ElapsedMilliseconds}",
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}