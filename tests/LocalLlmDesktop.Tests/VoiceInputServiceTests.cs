
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.Versioning;
using LocalLlmDesktop.Models;
using NAudio.Wave;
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
    public async Task RunAsync_keeps_file_during_callback_and_deletes_it_once_after_callback()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        await File.WriteAllBytesAsync(audioFilePath, new byte[] { 1, 2, 3 });

        var deletedPaths = new List<string>();
        var deleteFile = CreateDeleteTracker(deletedPaths);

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

        var callbackStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var callbackCompletion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            deleteFile);

        var runTask = service.RunAsync(
            async (text, _) =>
            {
                Assert.Equal("テスト音声", text);

                callbackStarted.TrySetResult(true);

                await callbackCompletion.Task;

                cancellationTokenSource.Cancel();
            },
            cancellationTokenSource.Token);

        await callbackStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        Assert.True(File.Exists(audioFilePath));
        Assert.Empty(deletedPaths);

        callbackCompletion.SetResult(true);

        await runTask;

        Assert.Equal(1, whisper.CallCount);
        Assert.Equal(new[] { audioFilePath }, deletedPaths);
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

        var deletedPaths = new List<string>();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            CreateDeleteTracker(deletedPaths));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                (_, _) => Task.CompletedTask,
                CancellationToken.None));

        Assert.Same(recordingError, exception);
        Assert.Equal(1, whisper.CallCount);
        Assert.False(File.Exists(audioFilePath));
        Assert.Equal(new[] { audioFilePath }, deletedPaths);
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

        var deletedPaths = new List<string>();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            CreateDeleteTracker(deletedPaths));

        await service.RunAsync(
            (_, _) => Task.CompletedTask,
            cancellationTokenSource.Token);

        Assert.Equal(1, whisper.CallCount);
        Assert.False(File.Exists(audioFilePath));
        Assert.Equal(new[] { audioFilePath }, deletedPaths);
    }

    [Fact]
    public async Task RunAsync_does_not_call_whisper_when_recording_fails()
    {
        var recordingError = new InvalidOperationException("Recording failed");

        var recorder = new StubAudioRecorder(
            "unused.wav",
            recordingError);

        var whisper = new StubWhisperService();
        var deletedPaths = new List<string>();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            CreateDeleteTracker(deletedPaths));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                (_, _) => Task.CompletedTask,
                CancellationToken.None));

        Assert.Same(recordingError, exception);
        Assert.Equal(0, whisper.CallCount);
        Assert.Empty(deletedPaths);
    }

    [Fact]
    public async Task RunAsync_deletes_silent_recording_when_transcription_is_empty()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        using (var writer = new WaveFileWriter(
            audioFilePath,
            new WaveFormat(16000, 16, 1)))
        {
            var silence = new byte[16000];
            writer.Write(silence, 0, silence.Length);
        }

        var deletedPaths = new List<string>();
        var deleteFile = CreateDeleteTracker(deletedPaths);

        var recorder = new StubAudioRecorder(audioFilePath);

        var whisper = new StubWhisperService(
            (path, _) =>
            {
                Assert.True(File.Exists(path));
                return Task.FromResult(string.Empty);
            });

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            deleteFile);

        var callbackCount = 0;

        var runTask = service.RunAsync(
            (_, _) =>
            {
                callbackCount++;
                return Task.CompletedTask;
            },
            cancellationTokenSource.Token);

        // 空の認識結果を処理した後、次の録音に進んだことを確認する。
        await recorder.SecondCallStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        Assert.Equal(1, whisper.CallCount);
        Assert.Equal(0, callbackCount);

        Assert.False(File.Exists(audioFilePath));
        Assert.Equal(new[] { audioFilePath }, deletedPaths);

        cancellationTokenSource.Cancel();

        await runTask;
    }

    [Fact]
    public async Task RunAsync_skips_transcription_and_deletes_file_when_no_speech_is_detected()
    {
        var audioFilePath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        await File.WriteAllBytesAsync(
            audioFilePath,
            new byte[] { 1, 2, 3 });

        var deletedPaths = new List<string>();
        var deleteFile = CreateDeleteTracker(deletedPaths);

        var recorder = new StubAudioRecorder(
            audioFilePath,
            firstRecordingHasSpeech: false);

        var whisper = new StubWhisperService();

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            deleteFile);

        var callbackCount = 0;

        var runTask = service.RunAsync(
            (_, _) =>
            {
                callbackCount++;
                return Task.CompletedTask;
            },
            cancellationTokenSource.Token);

        await recorder.SecondCallStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        Assert.Equal(2, recorder.CallCount);
        Assert.Equal(0, whisper.CallCount);
        Assert.Equal(0, callbackCount);

        Assert.False(File.Exists(audioFilePath));
        Assert.Equal(new[] { audioFilePath }, deletedPaths);

        cancellationTokenSource.Cancel();

        await runTask;
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task RunAsync_does_not_call_whisper_when_audio_trimming_fails()
    {
        var inputPath = Path.Combine(
            Path.GetTempPath(),
            $"VoiceInputServiceTests-{Guid.NewGuid():N}.wav");

        using (var writer = new WaveFileWriter(
            inputPath,
            new WaveFormat(8000, 16, 1)))
        {
            var data = new byte[16000];
            writer.Write(data, 0, data.Length);
        }

        var detector = new SpeechEndDetector(
            new StubVadService(
                new[]
                {
                    new SpeechSegment(
                        TimeSpan.FromMilliseconds(100),
                        TimeSpan.FromMilliseconds(300))
                }));

        detector.Process(new byte[16000]);

        var deletedPaths = new List<string>();
        var deleteFile = CreateDeleteTracker(deletedPaths);

        var recorder = new TrimmingFailureAudioRecorder(
            inputPath,
            detector,
            deleteFile);

        var whisper = new StubWhisperService();

        var service = new VoiceInputService(
            recorder,
            whisper,
            null,
            deleteFile);

        await Assert.ThrowsAsync<NotSupportedException>(
            () => service.RunAsync(
                (_, _) => Task.CompletedTask,
                CancellationToken.None));

        Assert.Equal(0, whisper.CallCount);

        // AudioRecorder側の失敗処理による削除だけが実行される。
        Assert.Equal(new[] { inputPath }, deletedPaths);
        Assert.False(File.Exists(inputPath));
    }

    private static Action<string?> CreateDeleteTracker(
    List<string> deletedPaths)
    {
        return path =>
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            deletedPaths.Add(path);

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        };
    }

    private sealed class StubVadService : IVadService
    {
        private readonly IReadOnlyList<SpeechSegment> _segments;

        public StubVadService(IReadOnlyList<SpeechSegment> segments)
        {
            _segments = segments;
        }

        public IReadOnlyList<SpeechSegment> DetectSpeech(
            ReadOnlySpan<float> samples)
        {
            return _segments;
        }

        public void Reset()
        {
        }

        public void Dispose()
        {
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class TrimmingFailureAudioRecorder : IAudioRecorder
    {
        private readonly string _inputPath;
        private readonly SpeechEndDetector _detector;
        private readonly Action<string?> _deleteFile;

        public TrimmingFailureAudioRecorder(
            string inputPath,
            SpeechEndDetector detector,
            Action<string?> deleteFile)
        {
            _inputPath = inputPath;
            _detector = detector;
            _deleteFile = deleteFile;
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

        public async Task<AudioRecordingResult> RecordUntilSilenceAsync(
            CancellationToken cancellationToken)
        {
            var outputPath =
                await AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                    _inputPath,
                    Task.CompletedTask,
                    null,
                    _detector,
                    cancellationToken,
                    _deleteFile);

            return new AudioRecordingResult(
                outputPath,
                HasSpeech: true);
        }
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

        private readonly bool _firstRecordingHasSpeech;

        public StubAudioRecorder(
            string audioFilePath = "first.wav",
            Exception? recordingError = null,
            bool firstRecordingHasSpeech = true)
        {
            _audioFilePath = audioFilePath;
            _recordingError = recordingError;
            _firstRecordingHasSpeech = firstRecordingHasSpeech;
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

        public async Task<AudioRecordingResult> RecordUntilSilenceAsync(
            CancellationToken cancellationToken)
        {
            if (_recordingError is not null)
            {
                throw _recordingError;
            }

            var callCount = Interlocked.Increment(ref _callCount);

            if (callCount == 1)
            {
                return new AudioRecordingResult(
                    _audioFilePath,
                    HasSpeech: _firstRecordingHasSpeech);
            }

            if (callCount == 2)
            {
                _secondCallStarted.TrySetResult(true);
            }

            await Task.Delay(
                Timeout.Infinite,
                cancellationToken);

            return new AudioRecordingResult(
                string.Empty,
                HasSpeech: false);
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
