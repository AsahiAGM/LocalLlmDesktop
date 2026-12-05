
using System;
using System.IO;
using NAudio.Wave;
using System.Buffers.Binary;

namespace LocalLlmDesktop.Services;

public static class WaveAudioTrimmer
{
    private const int ExpectedSampleRate = 16000;
    private const int ExpectedChannels = 1;
    private const int ExpectedBitsPerSample = 16;

    public static void Trim(
        string inputPath,
        string outputPath,
        TimeSpan speechStart,
        TimeSpan speechEnd,
        TimeSpan leadingPadding,
        TimeSpan trailingPadding)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        if (speechStart < TimeSpan.Zero
            || speechEnd <= speechStart)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speechStart),
                "Speech range is invalid.");
        }

        if (leadingPadding < TimeSpan.Zero
            || trailingPadding < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(leadingPadding),
                "Padding cannot be negative.");
        }

        var fullInputPath = Path.GetFullPath(inputPath);
        var fullOutputPath = Path.GetFullPath(outputPath);

        if (string.Equals(
            fullInputPath,
            fullOutputPath,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Input and output paths must be different.");
        }

        if (!File.Exists(fullInputPath))
        {
            throw new FileNotFoundException(
                "Input WAV file was not found.",
                fullInputPath);
        }

        using var reader = new WaveFileReader(fullInputPath);

        var format = reader.WaveFormat;

        if (format.Encoding != WaveFormatEncoding.Pcm
            || format.SampleRate != ExpectedSampleRate
            || format.Channels != ExpectedChannels
            || format.BitsPerSample != ExpectedBitsPerSample)
        {
            throw new NotSupportedException(
                "Only 16kHz, 16-bit, mono PCM WAV files are supported.");
        }

        var blockAlign = format.BlockAlign;

        if (reader.Length % blockAlign != 0)
        {
            throw new InvalidDataException(
                "WAV data length is not aligned to sample frames.");
        }

        var totalSamples = reader.Length / blockAlign;

        var totalDurationTicks =
            (decimal)totalSamples
            * TimeSpan.TicksPerSecond
            / ExpectedSampleRate;

        if ((decimal)speechStart.Ticks >= totalDurationTicks)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speechStart),
                "Speech start is outside the audio data.");
        }

        var requestedStartTicks = Math.Max(
            0m,
            (decimal)speechStart.Ticks - leadingPadding.Ticks);

        var requestedEndTicks = Math.Min(
            totalDurationTicks,
            (decimal)speechEnd.Ticks + trailingPadding.Ticks);

        var startSample = (long)Math.Floor(
            requestedStartTicks * ExpectedSampleRate
            / TimeSpan.TicksPerSecond);

        var endSample = (long)Math.Ceiling(
            requestedEndTicks * ExpectedSampleRate
            / TimeSpan.TicksPerSecond);

        startSample = Math.Clamp(startSample, 0, totalSamples);
        endSample = Math.Clamp(endSample, 0, totalSamples);

        if (endSample <= startSample)
        {
            throw new InvalidDataException(
                "Calculated audio range is empty.");
        }

        var startByte = checked(startSample * blockAlign);
        var remainingBytes = checked(
            (endSample - startSample) * blockAlign);

        reader.Position = startByte;

        var outputDirectory = Path.GetDirectoryName(fullOutputPath);

        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var outputCreated = false;

        try
        {
            using var outputStream = new FileStream(
                fullOutputPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            outputCreated = true;

            using var writer = new WaveFileWriter(
                outputStream,
                format);

            var buffer = new byte[8192];

            while (remainingBytes > 0)
            {
                var bytesToRead = (int)Math.Min(
                    buffer.Length,
                    remainingBytes);

                var bytesRead = reader.Read(
                    buffer,
                    0,
                    bytesToRead);

                if (bytesRead <= 0)
                {
                    throw new EndOfStreamException(
                        "Unexpected end of WAV data.");
                }

                if (bytesRead % blockAlign != 0)
                {
                    throw new InvalidDataException(
                        "Read data is not aligned to sample frames.");
                }

                writer.Write(buffer, 0, bytesRead);

                remainingBytes -= bytesRead;
            }
        }
        catch
        {
            if (outputCreated)
            {
                try
                {
                    File.Delete(fullOutputPath);
                }
                catch
                {
                    // Preserve the original exception.
                }
            }

            throw;
        }
    }
}
