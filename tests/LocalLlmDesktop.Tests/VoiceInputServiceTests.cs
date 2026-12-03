
using System;
using System.Threading;
using System.Threading.Tasks;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class VoiceInputServiceTests
{
    [Fact]
    public async Task RunAsync_does_not_start_next_recording_until_callback_completes()
    {
        var recorder = new StubAudioRecorder();
        var whisper = new StubWhisperService();

        var service = new VoiceInputService(
            recorder,
            whisper);

        var callbackStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        var callbackCompletion =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var callbackCount = 0;

        var runTask = service.RunAsync(
            async (text, cancellationToken) =>
            {
                callbackCount++;
                callbackStarted.TrySetResult(true);

                await callbackCompletion.Task.WaitAsync(
                    cancellationToken);
            },
            cancellationTokenSource.Token);

        await callbackStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        // コールバックが完了するまでは次の録音を開始しない
        Assert.Equal(1, recorder.CallCount);

        callbackCompletion.TrySetResult(true);

        await recorder.SecondCallStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        Assert.Equal(2, recorder.CallCount);
        Assert.Equal(1, callbackCount);

        cancellationTokenSource.Cancel();

        await runTask;

        Assert.Equal(1, callbackCount);
    }

    private sealed class StubAudioRecorder : IAudioRecorder
    {
        private int _callCount;

        public int CallCount =>
            Volatile.Read(ref _callCount);

        public TaskCompletionSource<bool> SecondCallStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool StartRecording()
        {
            throw new NotSupportedException();
        }

        public Task<string> StopRecordingAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public async Task<string> RecordUntilSilenceAsync(
            CancellationToken cancellationToken)
        {
            var callCount = Interlocked.Increment(
                ref _callCount);

            if (callCount == 1)
            {
                return "first.wav";
            }

            SecondCallStarted.TrySetResult(true);

            await Task.Delay(
                Timeout.Infinite,
                cancellationToken);

            return string.Empty;
        }
    }

    private sealed class StubWhisperService : IWhisperService
    {
        public Task<string> TranscribeAsync(
            string audioFilePath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult("テスト音声");
        }

        public void Dispose()
        {
        }
    }
}
