
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.Versioning;
using LocalLlmDesktop.Services;
using NAudio.Wave;
using Xunit;
using System.Threading;
using System.Threading.Tasks;
using LocalLlmDesktop.Models;

namespace LocalLlmDesktop.Tests;

[SupportedOSPlatform("windows")]
public class AudioRecorderTests
{
    [Fact]
    public void FinalizeRecordingFile_trims_speech_range_and_deletes_original()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var result = AudioRecorder.FinalizeRecordingFile(
            inputPath,
            outputPath,
            TimeSpan.FromMilliseconds(500),
            TimeSpan.FromMilliseconds(1500));

        Assert.Equal(outputPath, result);
        Assert.False(File.Exists(inputPath));
        Assert.True(File.Exists(outputPath));

        using var reader = new WaveFileReader(outputPath);

        Assert.Equal(16000, reader.WaveFormat.SampleRate);
        Assert.Equal(1, reader.WaveFormat.Channels);
        Assert.Equal(16, reader.WaveFormat.BitsPerSample);

        // 500ms - 200ms = 300ms
        // 1500ms + 200ms = 1700ms
        // 1400ms * 16000 samples/sec * 2 bytes
        Assert.Equal(44800, reader.Length);
    }

    [Fact]
    public void FinalizeRecordingFile_returns_original_when_speech_was_not_detected()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var originalBytes = File.ReadAllBytes(inputPath);

        var result = AudioRecorder.FinalizeRecordingFile(
            inputPath,
            outputPath,
            null,
            null);

        Assert.Equal(inputPath, result);
        Assert.True(File.Exists(inputPath));
        Assert.False(File.Exists(outputPath));

        Assert.Equal(
            originalBytes,
            File.ReadAllBytes(inputPath));
    }

    [Fact]
    public void FinalizeRecordingFile_throws_when_only_one_speech_boundary_exists()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        Assert.Throws<InvalidOperationException>(
            () => AudioRecorder.FinalizeRecordingFile(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(500),
                null));

        Assert.True(File.Exists(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public void FinalizeRecordingFile_preserves_original_when_trimming_fails()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        var unsupportedFormat = new WaveFormat(8000, 16, 1);

        CreateWaveFile(
            inputPath,
            CreateTestPcmData(16000),
            unsupportedFormat);

        var originalBytes = File.ReadAllBytes(inputPath);

        Assert.Throws<NotSupportedException>(
            () => AudioRecorder.FinalizeRecordingFile(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromMilliseconds(1500)));

        Assert.True(File.Exists(inputPath));
        Assert.False(File.Exists(outputPath));

        Assert.Equal(
            originalBytes,
            File.ReadAllBytes(inputPath));
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_waits_for_processing_before_reading_speech_range()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var detector = new SpeechEndDetector(
            new StubVadService(
                new[]
                {
                    new SpeechSegment(
                        TimeSpan.FromMilliseconds(100),
                        TimeSpan.FromMilliseconds(300))
                }));

        var processingCompletion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var finalizeTask =
            AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                processingCompletion.Task,
                null,
                detector,
                CancellationToken.None);

        // Finalization must wait for VAD processing.
        Assert.False(finalizeTask.IsCompleted);
        Assert.True(File.Exists(inputPath));

        // Simulate the final VAD result being produced by the processing task.
        detector.Process(new byte[16000]);

        processingCompletion.SetResult(true);

        var result = await finalizeTask;

        Assert.NotEqual(inputPath, result);
        Assert.False(File.Exists(inputPath));
        Assert.True(File.Exists(result));

        using var reader = new WaveFileReader(result);

        // 100ms - 200ms is clamped to 0ms.
        // 300ms + 200ms = 500ms.
        // 500ms * 16000 samples/sec * 2 bytes = 16000 bytes.
        Assert.Equal(16000, reader.Length);
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_returns_original_when_speech_was_not_detected()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var detector = new SpeechEndDetector(
            new StubVadService(Array.Empty<SpeechSegment>()));

        var result =
            await AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                Task.CompletedTask,
                null,
                detector,
                CancellationToken.None);

        Assert.Equal(inputPath, result);
        Assert.True(File.Exists(inputPath));
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_deletes_original_when_processing_fails()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var detector = new SpeechEndDetector(
            new StubVadService(Array.Empty<SpeechSegment>()));

        var processingError = new InvalidOperationException("VAD failed");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                Task.FromException(processingError),
                null,
                detector,
                CancellationToken.None));

        Assert.Same(processingError, exception.InnerException);
        Assert.False(File.Exists(inputPath));
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_deletes_original_once_when_trimming_fails()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(
            inputPath,
            CreateTestPcmData(16000),
            new WaveFormat(8000, 16, 1));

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

        Action<string?> deleteFile = path =>
        {
            if (path is null)
            {
                return;
            }

            deletedPaths.Add(path);

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        };

        await Assert.ThrowsAsync<NotSupportedException>(
            () => AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                Task.CompletedTask,
                null,
                detector,
                CancellationToken.None,
                deleteFile));

        Assert.Equal(new[] { inputPath }, deletedPaths);
        Assert.False(File.Exists(inputPath));
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_deletes_original_when_cancelled_before_finalization()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var detector = new SpeechEndDetector(
            new StubVadService(Array.Empty<SpeechSegment>()));

        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                Task.CompletedTask,
                null,
                detector,
                cancellationTokenSource.Token));

        Assert.False(File.Exists(inputPath));
    }

    [Fact]
    public async Task FinalizeRecordingAfterProcessingAsync_deletes_finalized_file_once_when_cancelled_after_finalization()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var detector = new SpeechEndDetector(
            new StubVadService(
                new[]
                {
                    new SpeechSegment(
                        TimeSpan.FromMilliseconds(100),
                        TimeSpan.FromMilliseconds(300))
                }));

        detector.Process(new byte[16000]);

        using var cancellationTokenSource = new CancellationTokenSource();

        var deletedPaths = new List<string>();

        Action<string?> deleteFile = path =>
        {
            if (path is null)
            {
                return;
            }

            deletedPaths.Add(path);

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            // 元ファイル削除後にキャンセルする。
            // この時点ではトリミング済みファイルが生成されている。
            if (path == inputPath)
            {
                cancellationTokenSource.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AudioRecorder.FinalizeRecordingAfterProcessingAsync(
                inputPath,
                Task.CompletedTask,
                null,
                detector,
                cancellationTokenSource.Token,
                deleteFile));

        Assert.Equal(2, deletedPaths.Count);
        Assert.Equal(inputPath, deletedPaths[0]);
        Assert.NotEqual(inputPath, deletedPaths[1]);

        Assert.False(File.Exists(inputPath));
        Assert.False(File.Exists(deletedPaths[1]));
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_returns_false_when_timeout_occurs()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var result = await AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
            speechStarted.Task,
            TimeSpan.FromMilliseconds(50),
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_returns_true_when_speech_starts_before_timeout()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var waitTask = AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
            speechStarted.Task,
            TimeSpan.FromMilliseconds(500),
            CancellationToken.None);

        await Task.Delay(50);
        speechStarted.SetResult();

        var result = await waitTask;

        Assert.True(result);
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_does_not_timeout_after_speech_has_started()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var waitTask = AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
            speechStarted.Task,
            TimeSpan.FromMilliseconds(50),
            CancellationToken.None);

        speechStarted.SetResult();

        var result = await waitTask;

        // 初期無音タイムアウト時間を超えても、結果は変化しない。
        await Task.Delay(100);

        Assert.True(result);
        Assert.True(waitTask.IsCompletedSuccessfully);
    }

    private static byte[] CreateTestPcmData(int sampleCount)
    {
        var data = new byte[sampleCount * 2];

        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i % 256);
        }

        return data;
    }

    [Fact]
    public async Task WaitForSpeechAndStopAsync_stops_recording_when_initial_silence_times_out()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var silenceDetected = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var stopCallCount = 0;

        Task<string> StopRecording(CancellationToken cancellationToken)
        {
            stopCallCount++;
            return Task.FromResult("silent.wav");
        }

        var result = await AudioRecorder.WaitForSpeechAndStopAsync(
            speechStarted.Task,
            silenceDetected.Task,
            TimeSpan.FromMilliseconds(50),
            CancellationToken.None,
            StopRecording);

        Assert.False(result.HasSpeech);
        Assert.Equal("silent.wav", result.AudioFilePath);
        Assert.Equal(1, stopCallCount);
    }

    [Fact]
    public async Task WaitForSpeechAndStopAsync_waits_for_silence_after_speech_starts()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var silenceDetected = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var stopCallCount = 0;

        Task<string> StopRecording(CancellationToken cancellationToken)
        {
            stopCallCount++;
            return Task.FromResult("speech.wav");
        }

        speechStarted.SetResult();

        var waitTask = AudioRecorder.WaitForSpeechAndStopAsync(
            speechStarted.Task,
            silenceDetected.Task,
            TimeSpan.FromMilliseconds(50),
            CancellationToken.None,
            StopRecording);

        await Task.Delay(100);

        Assert.False(waitTask.IsCompleted);
        Assert.Equal(0, stopCallCount);

        silenceDetected.SetResult();

        var result = await waitTask;

        Assert.True(result.HasSpeech);
        Assert.Equal("speech.wav", result.AudioFilePath);
        Assert.Equal(1, stopCallCount);
    }

    [Fact]
    public async Task WaitForSpeechAndStopAsync_propagates_cancellation_before_speech_starts()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var silenceDetected = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        var stopCallCount = 0;

        Task<string> StopRecording(CancellationToken cancellationToken)
        {
            stopCallCount++;
            return Task.FromResult("unexpected.wav");
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AudioRecorder.WaitForSpeechAndStopAsync(
                speechStarted.Task,
                silenceDetected.Task,
                TimeSpan.FromSeconds(10),
                cancellationTokenSource.Token,
                StopRecording));

        Assert.Equal(0, stopCallCount);
    }

    [Fact]
    public async Task WaitForSpeechAndStopAsync_propagates_speech_start_error()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var silenceDetected = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var expectedException = new InvalidOperationException(
            "VAD processing failed.");

        speechStarted.SetException(expectedException);

        var stopCallCount = 0;

        Task<string> StopRecording(CancellationToken cancellationToken)
        {
            stopCallCount++;
            return Task.FromResult("unexpected.wav");
        }

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AudioRecorder.WaitForSpeechAndStopAsync(
                speechStarted.Task,
                silenceDetected.Task,
                TimeSpan.FromSeconds(10),
                CancellationToken.None,
                StopRecording));

        Assert.Same(expectedException, exception);
        Assert.Equal(0, stopCallCount);
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_propagates_invalid_operation_exception()
    {
        var expectedException = new InvalidOperationException(
            "VAD processing failed.");

        var speechStarted = Task.FromException(expectedException);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
                speechStarted,
                TimeSpan.FromSeconds(10),
                CancellationToken.None));

        Assert.Same(expectedException, exception);
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_propagates_timeout_exception_from_speech_task()
    {
        var expectedException = new TimeoutException(
            "VAD processing timed out.");

        var speechStarted = Task.FromException(expectedException);

        var exception = await Assert.ThrowsAsync<TimeoutException>(
            () => AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
                speechStarted,
                TimeSpan.FromSeconds(10),
                CancellationToken.None));

        Assert.Same(expectedException, exception);
    }

    [Fact]
    public async Task WaitForSpeechStartOrTimeoutAsync_propagates_cancellation()
    {
        var speechStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AudioRecorder.WaitForSpeechStartOrTimeoutAsync(
                speechStarted.Task,
                TimeSpan.FromSeconds(10),
                cancellationTokenSource.Token));
    }

    private static void CreateWaveFile(
        string path,
        byte[] audioData,
        WaveFormat? format = null)
    {
        using var writer = new WaveFileWriter(
            path,
            format ?? new WaveFormat(16000, 16, 1));

        writer.Write(audioData, 0, audioData.Length);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"AudioRecorderTests-{Guid.NewGuid():N}");

        public TemporaryDirectory()
        {
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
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
}
