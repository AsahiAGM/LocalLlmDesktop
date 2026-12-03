using System;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

[SupportedOSPlatform("windows")]
public class AudioPlaybackServiceTests
{
    [Fact]
    public async Task PlayAsync_throws_when_audio_data_is_null()
    {
        var service = new AudioPlaybackService();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => service.PlayAsync(null!));
    }

    [Fact]
    public async Task PlayAsync_throws_when_audio_data_is_empty()
    {
        var service = new AudioPlaybackService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.PlayAsync(Array.Empty<byte>()));
    }

    [Fact]
    public async Task PlayAsync_cancels_before_playback_starts()
    {
        var service = new AudioPlaybackService();

        using var cancellationTokenSource =
            new CancellationTokenSource();

        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.PlayAsync(
                [1, 2, 3, 4],
                cancellationTokenSource.Token));
    }
}