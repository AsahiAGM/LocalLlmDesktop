
using Whisper.net;
using Whisper.net.Ggml;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

var rootDirectory = Directory.GetCurrentDirectory();

var modelPath = Path.Combine(
    rootDirectory,
    "STT_Models",
    "ggml-silero-v6.2.0.bin");

if (args.Length != 1)
{
    Console.WriteLine("Usage: VadProbe <wav-file-path>");
    return;
}

var wavPath = Path.GetFullPath(args[0]);

if (!File.Exists(wavPath))
{
    Console.WriteLine($"WAV file not found: {wavPath}");
    return;
}

var convertedWavPath = Path.Combine(
    Path.GetDirectoryName(wavPath)!,
    Path.GetFileNameWithoutExtension(wavPath) + "_16k_mono.wav");

if (File.Exists(convertedWavPath))
{
    Console.WriteLine(
        $"Output file already exists: {convertedWavPath}");
    return;
}

using (var reader = new AudioFileReader(wavPath))
{
    ISampleProvider sampleProvider = reader;

    if (reader.WaveFormat.Channels == 2)
    {
        sampleProvider = new StereoToMonoSampleProvider(sampleProvider)
        {
            LeftVolume = 0.5f,
            RightVolume = 0.5f
        };
    }
    else if (reader.WaveFormat.Channels != 1)
    {
        throw new NotSupportedException(
            "Only mono and stereo audio are supported.");
    }

    if (sampleProvider.WaveFormat.SampleRate != 16000)
    {
        sampleProvider = new WdlResamplingSampleProvider(
            sampleProvider,
            16000);
    }

    WaveFileWriter.CreateWaveFile16(
        convertedWavPath,
        sampleProvider);
}

wavPath = convertedWavPath;

Console.WriteLine($"Converted WAV: {wavPath}");

Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);

if (!File.Exists(modelPath))
{
    Console.WriteLine("Downloading Silero VAD model...");

    using var modelStream =
        await WhisperGgmlDownloader.Default
            .GetGgmlSileroVadModelAsync();

    using var fileWriter = File.Create(modelPath);

    await modelStream.CopyToAsync(fileWriter);

    Console.WriteLine("Download completed.");
}

Console.WriteLine("Initializing VAD...");

using var comparisonVadFactory =
    WhisperVadFactory.FromPath(modelPath);

using var comparisonVadProcessor =
    comparisonVadFactory.CreateBuilder()
        .WithThreshold(0.5f)
        .WithMinSpeechDuration(TimeSpan.FromMilliseconds(100))
        .Build();

using var streamingVadFactory =
    WhisperVadFactory.FromPath(modelPath);

using var streamingVadProcessor =
    streamingVadFactory.CreateBuilder()
        .WithThreshold(0.5f)
        .WithMinSpeechDuration(TimeSpan.FromMilliseconds(100))
        .Build();

Console.WriteLine("VAD initialized.");

Console.WriteLine($"Input: {wavPath}");

Console.WriteLine("Running one-shot VAD comparison...");

using (var comparisonStream = File.OpenRead(wavPath))
{
    var comparisonSegments =
        await comparisonVadProcessor.DetectSpeechAsync(comparisonStream);

    Console.WriteLine(
        $"One-shot detected segments: {comparisonSegments.Count}");

    foreach (var segment in comparisonSegments)
    {
        Console.WriteLine(
            $"{segment.Start.TotalSeconds:F2}s -> " +
            $"{segment.End.TotalSeconds:F2}s");
    }
}

Console.WriteLine("Starting streaming VAD test...");

streamingVadProcessor.ResetState();

using var sampleReader = new AudioFileReader(wavPath);
var streamingSampleProvider = sampleReader.ToSampleProvider();

const int frameSize = 8000;

var buffer = new float[frameSize];

var chunkCount = 0;
var totalSamplesRead = 0;

while (true)
{
    var samplesRead = 0;

    while (samplesRead < frameSize)
    {
        var read = streamingSampleProvider.Read(
            buffer.AsSpan(samplesRead, frameSize - samplesRead));

        if (read == 0)
        {
            break;
        }

        samplesRead += read;
    }

    if (samplesRead == 0)
    {
        break;
    }

    var blockStart = (double)totalSamplesRead / 16000;

    var segments =
        streamingVadProcessor.DetectSpeechNoReset(
            buffer.AsSpan(0, samplesRead));

    Console.WriteLine();
    Console.WriteLine(
        $"Block {blockStart:F2}s, " +
        $"{(double)samplesRead / 16000:F2}s");

    Console.WriteLine(
        $"Detected segments: {segments.Count}");

    foreach (var segment in segments)
    {
        Console.WriteLine(
            $"Local: {segment.Start.TotalSeconds:F2}s -> " +
            $"{segment.End.TotalSeconds:F2}s");

        Console.WriteLine(
            $"Absolute: " +
            $"{blockStart + segment.Start.TotalSeconds:F2}s -> " +
            $"{blockStart + segment.End.TotalSeconds:F2}s");
    }

    totalSamplesRead += samplesRead;
    chunkCount++;
}

Console.WriteLine();
Console.WriteLine($"Processed chunks: {chunkCount}");
Console.WriteLine("Streaming VAD test completed.");
