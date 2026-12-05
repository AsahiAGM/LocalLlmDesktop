
using System;
using System.IO;
//using System.Buffers.Binary;
using LocalLlmDesktop.Services;
using NAudio.Wave;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class WaveAudioTrimmerTests
{
    [Fact]
    public void Trim_preserves_speech_and_padding_with_correct_wave_format()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        var inputData = CreateTestPcmData(32000);
        CreateWaveFile(inputPath, inputData);

        WaveAudioTrimmer.Trim(
            inputPath,
            outputPath,
            TimeSpan.FromMilliseconds(500),
            TimeSpan.FromMilliseconds(1500),
            TimeSpan.FromMilliseconds(200),
            TimeSpan.FromMilliseconds(200));

        using var reader = new WaveFileReader(outputPath);

        Assert.Equal(16000, reader.WaveFormat.SampleRate);
        Assert.Equal(1, reader.WaveFormat.Channels);
        Assert.Equal(16, reader.WaveFormat.BitsPerSample);

        // 0.3秒から1.7秒までの1.4秒分を期待する。
        var expectedStartByte = 4800 * 2;
        var expectedLength = 22400 * 2;

        Assert.Equal(expectedLength, reader.Length);

        var actualData = ReadAllAudioData(reader);

        var expectedData = new byte[expectedLength];

        Array.Copy(
            inputData,
            expectedStartByte,
            expectedData,
            0,
            expectedLength);

        Assert.Equal(expectedData, actualData);
    }

    [Fact]
    public void Trim_clamps_padding_to_audio_boundaries()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        var inputData = CreateTestPcmData(32000);
        CreateWaveFile(inputPath, inputData);

        WaveAudioTrimmer.Trim(
            inputPath,
            outputPath,
            TimeSpan.FromMilliseconds(50),
            TimeSpan.FromMilliseconds(1950),
            TimeSpan.FromMilliseconds(200),
            TimeSpan.FromMilliseconds(200));

        using var reader = new WaveFileReader(outputPath);

        var actualData = ReadAllAudioData(reader);

        // 前後の余白が録音範囲を越えるため、全データが残る。
        Assert.Equal(inputData, actualData);
    }

    [Fact]
    public void Trim_does_not_overwrite_existing_output_file()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        var inputData = CreateTestPcmData(32000);
        CreateWaveFile(inputPath, inputData);

        var originalInputBytes = File.ReadAllBytes(inputPath);

        var existingOutputBytes = new byte[]
        {
            0x4C, 0x4C, 0x44, 0x54, 0x45, 0x53, 0x54
        };

        File.WriteAllBytes(outputPath, existingOutputBytes);

        Assert.Throws<IOException>(
            () => WaveAudioTrimmer.Trim(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromMilliseconds(1500),
                TimeSpan.FromMilliseconds(200),
                TimeSpan.FromMilliseconds(200)));

        Assert.Equal(
            existingOutputBytes,
            File.ReadAllBytes(outputPath));

        Assert.Equal(
            originalInputBytes,
            File.ReadAllBytes(inputPath));
    }

    // [Fact]
    // public void Trim_deletes_partial_output_when_reading_fails()
    // {
    //     using var temp = new TemporaryDirectory();

    //     var inputPath = Path.Combine(temp.Path, "input.wav");
    //     var outputPath = Path.Combine(temp.Path, "output.wav");

    //     // 実際の音声データは2秒分。
    //     var inputData = CreateTestPcmData(32000);
    //     CreateWaveFile(inputPath, inputData);

    //     // WAVのdataチャンクサイズを3秒分に偽装する。
    //     var inputBytes = File.ReadAllBytes(inputPath);
    //     var dataChunkOffset = inputBytes.AsSpan().IndexOf("data"u8);

    //     Assert.True(dataChunkOffset >= 0);

    //     BinaryPrimitives.WriteUInt32LittleEndian(
    //         inputBytes.AsSpan(dataChunkOffset + 4, 4),
    //         96000);

    //     File.WriteAllBytes(inputPath, inputBytes);

    //     var originalInputBytes = File.ReadAllBytes(inputPath);

    //     Assert.Throws<EndOfStreamException>(
    //         () => WaveAudioTrimmer.Trim(
    //             inputPath,
    //             outputPath,
    //             TimeSpan.FromMilliseconds(1500),
    //             TimeSpan.FromMilliseconds(2500),
    //             TimeSpan.FromMilliseconds(200),
    //             TimeSpan.FromMilliseconds(200)));

    //     Assert.False(File.Exists(outputPath));

    //     Assert.Equal(
    //         originalInputBytes,
    //         File.ReadAllBytes(inputPath));
    // }

    [Theory]
    [InlineData(500, 500, 0, 0)]
    [InlineData(1000, 500, 0, 0)]
    [InlineData(500, 1000, -1, 0)]
    [InlineData(500, 1000, 0, -1)]
    public void Trim_throws_when_speech_range_or_padding_is_invalid(
        int speechStartMs,
        int speechEndMs,
        int leadingPaddingMs,
        int trailingPaddingMs)
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => WaveAudioTrimmer.Trim(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(speechStartMs),
                TimeSpan.FromMilliseconds(speechEndMs),
                TimeSpan.FromMilliseconds(leadingPaddingMs),
                TimeSpan.FromMilliseconds(trailingPaddingMs)));

        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public void Trim_throws_when_speech_start_is_outside_audio()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => WaveAudioTrimmer.Trim(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(2100),
                TimeSpan.FromMilliseconds(2200),
                TimeSpan.Zero,
                TimeSpan.Zero));

        Assert.False(File.Exists(outputPath));
    }

    [Theory]
    [InlineData(8000, 1)]
    [InlineData(16000, 2)]
    public void Trim_throws_when_wave_format_is_not_supported(
        int sampleRate,
        int channels)
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");
        var outputPath = Path.Combine(temp.Path, "output.wav");

        var format = new WaveFormat(
            sampleRate,
            16,
            channels);

        var inputData = new byte[
            sampleRate * channels * 2];

        CreateWaveFile(inputPath, inputData, format);

        Assert.Throws<NotSupportedException>(
            () => WaveAudioTrimmer.Trim(
                inputPath,
                outputPath,
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.Zero,
                TimeSpan.Zero));

        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public void Trim_throws_when_input_and_output_paths_are_identical()
    {
        using var temp = new TemporaryDirectory();

        var inputPath = Path.Combine(temp.Path, "input.wav");

        CreateWaveFile(inputPath, CreateTestPcmData(32000));

        var originalData = File.ReadAllBytes(inputPath);

        Assert.Throws<ArgumentException>(
            () => WaveAudioTrimmer.Trim(
                inputPath,
                inputPath,
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromMilliseconds(1500),
                TimeSpan.Zero,
                TimeSpan.Zero));

        Assert.Equal(originalData, File.ReadAllBytes(inputPath));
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

    private static byte[] ReadAllAudioData(
        WaveFileReader reader)
    {
        var data = new byte[checked((int)reader.Length)];
        var totalRead = 0;

        while (totalRead < data.Length)
        {
            var bytesRead = reader.Read(
                data,
                totalRead,
                data.Length - totalRead);

            if (bytesRead == 0)
            {
                break;
            }

            totalRead += bytesRead;
        }

        Assert.Equal(data.Length, totalRead);

        return data;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"WaveAudioTrimmerTests-{Guid.NewGuid():N}");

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
