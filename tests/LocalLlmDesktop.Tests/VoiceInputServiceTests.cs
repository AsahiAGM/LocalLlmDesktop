
using System;
using System.IO;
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

    [Fact]
    public async Task RunAsync_passes_recorded_file_to_whisper_and_deletes_it_after_callback()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        await File.WriteAllBytesAsync(audioFilePath, new byte[] { 1, 2, 3 });

        var recorder = new StubAudioRecorder(audioFilePath);
        var whisper = new StubWhisperService(
            (path, _) =>
            {
                Assert.Equal(audioFilePath, path);
                Assert.True(File.Exists(path));

                return Task.FromResult("テスト音声");
            });

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var service = new VoiceInputService(recorder, whisper);

        await service.RunAsync(
            (text, _) =>
            {
                Assert.Equal("テスト音声", text);
                cancellationTokenSource.Cancel();

                return Task.CompletedTask;
            },
            cancellationTokenSource.Token);

        Assert.Equal(audioFilePath, whisper.LastAudioFilePath);
        Assert.Equal(1, whisper.CallCount);
        Assert.False(File.Exists(audioFilePath));
    }

    [Fact]
    public async Task RunAsync_deletes_recorded_file_when_whisper_fails()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        await File.WriteAllBytesAsync(audioFilePath, new byte[] { 1, 2, 3 });

        var recordingError = new InvalidOperationException("Whisper failed");

        var recorder = new StubAudioRecorder(audioFilePath);
        var whisper = new StubWhisperService(
            (_, _) => Task.FromException<string>(recordingError));

        var service = new VoiceInputService(recorder, whisper);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                (_, _) => Task.CompletedTask,
                CancellationToken.None));

        Assert.Same(recordingError, exception);
        Assert.Equal(1, whisper.CallCount);
        Assert.False(File.Exists(audioFilePath));
    }

    [Fact]
    public async Task RunAsync_deletes_recorded_file_when_whisper_is_cancelled()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        await File.WriteAllBytesAsync(audioFilePath, new byte[] { 1, 2, 3 });

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var recorder = new StubAudioRecorder(audioFilePath);
        var whisper = new StubWhisperService(
            (_, _) =>
            {
                cancellationTokenSource.Cancel();

                return Task.FromException<string>(
                    new OperationCanceledException(
                        cancellationTokenSource.Token));
            });

        var service = new VoiceInputService(recorder, whisper);

        await service.RunAsync(
            (_, _) => Task.CompletedTask,
            cancellationTokenSource.Token);

        Assert.Equal(1, whisper.CallCount);
        Assert.False(File.Exists(audioFilePath));
    }

    [Fact]
    public async Task RunAsync_does_not_call_whisper_when_recording_fails()
    {
        var recordingError = new InvalidOperationException("Recording failed");

        var recorder = new StubAudioRecorder(
            "unused.wav",
            recordingError);

        var whisper = new StubWhisperService();
        var service = new VoiceInputService(recorder, whisper);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                (_, _) => Task.CompletedTask,
                CancellationToken.None));

        Assert.Same(recordingError, exception);
        Assert.Equal(0, whisper.CallCount);
    }
    
    private sealed class StubAudioRecorder : IAudioRecorder
    {
        private readonly string _audioFilePath;
        private readonly Exception? _recordingError;
        private readonly TaskCompletionSource<bool> _secondCallStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _callCount;

        public int CallCount => Volatile.Read(ref _callCount);

        public TaskCompletionSource<bool> SecondCallStarted
            => _secondCallStarted;

        public StubAudioRecorder(
            string audioFilePath = "first.wav",
            Exception? recordingError = null)
        {
            _audioFilePath = audioFilePath;
            _recordingError = recordingError;
        }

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
            if (_recordingError is not null)
            {
                throw _recordingError;
            }

            var callCount = Interlocked.Increment(ref _callCount);

            if (callCount == 1)
            {
                return _audioFilePath;
            }

            if (callCount == 2)
            {
                _secondCallStarted.TrySetResult(true);
            }

            await Task.Delay(
                Timeout.Infinite,
                cancellationToken);

            return string.Empty;
        }
    }

    private sealed class StubWhisperService : IWhisperService
    {
        private readonly Func<
            string,
            CancellationToken,
            Task<string>> _transcribe;

        public int CallCount { get; private set; }

        public string? LastAudioFilePath { get; private set; }

        public StubWhisperService(
            Func<string, CancellationToken, Task<string>>? transcribe = null)
        {
            _transcribe = transcribe
                ?? ((_, _) => Task.FromResult("テスト音声"));
        }

        public Task<string> TranscribeAsync(
            string audioFilePath,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastAudioFilePath = audioFilePath;

            return _transcribe(
                audioFilePath,
                cancellationToken);
        }

        public void Dispose()
        {
        }
    }
}
