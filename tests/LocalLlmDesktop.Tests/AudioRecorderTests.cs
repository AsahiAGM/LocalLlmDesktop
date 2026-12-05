
using System;
using System.IO;
using System.Runtime.Versioning;
using LocalLlmDesktop.Services;
using NAudio.Wave;
using Xunit;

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

    private static byte[] CreateTestPcmData(int sampleCount)
    {
        var data = new byte[sampleCount * 2];

        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i % 256);
        }

        return data;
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
}
