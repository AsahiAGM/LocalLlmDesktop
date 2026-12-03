using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using NAudio.Wave;

namespace LocalLlmDesktop.Services;

[SupportedOSPlatform("windows")]
public class AudioPlaybackService : IAudioPlaybackService
{
    private readonly Func<IWavePlayer> _outputFactory;

    public AudioPlaybackService()
        : this(() => new WaveOut())
    {
    }

    public AudioPlaybackService(Func<IWavePlayer> outputFactory)
    {
        ArgumentNullException.ThrowIfNull(outputFactory);
        _outputFactory = outputFactory;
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
    }
}