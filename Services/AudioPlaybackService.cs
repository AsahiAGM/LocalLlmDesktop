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
        using var output = new WaveOutEvent();

        var playbackStopped =
            new TaskCompletionSource<Exception?>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        output.PlaybackStopped += (_, e) =>
        {
            playbackStopped.TrySetResult(e.Exception);
        };

        using var cancellationRegistration =
            cancellationToken.Register(() => output.Stop());

        output.Init(reader);
        output.Play();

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