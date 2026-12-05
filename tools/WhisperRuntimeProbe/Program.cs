
using System.Diagnostics;
using NAudio.Wave;
using Whisper.net;
using Whisper.net.LibraryLoader;

if (args.Length < 2)
{
    Console.WriteLine(
        "Usage: WhisperRuntimeProbe <model-path> <audio-path> [audio-path ...]");
    return;
}

var modelPath = Path.GetFullPath(args[0]);

if (!File.Exists(modelPath))
{
    Console.WriteLine($"ERROR: Model file not found: {modelPath}");
    return;
}

var audioPaths = args[1..]
    .Select(Path.GetFullPath)
    .ToArray();

foreach (var audioPath in audioPaths)
{
    if (!File.Exists(audioPath))
    {
        Console.WriteLine($"ERROR: Audio file not found: {audioPath}");
        return;
    }
}

// CUDA以外のランタイムを候補から除外する。
// CUDAが利用できない場合は初期化に失敗させる。
RuntimeOptions.RuntimeLibraryOrder =
[
    RuntimeLibrary.Cuda
];

Console.WriteLine($"Model: {modelPath}");
Console.WriteLine("Initializing Whisper...");

using var factory = WhisperFactory.FromPath(modelPath);

Console.WriteLine($"Loaded Runtime: {RuntimeOptions.LoadedLibrary}");
Console.WriteLine("Runtime Information:");
Console.WriteLine(WhisperFactory.GetRuntimeInfo());
Console.WriteLine("Initialization completed.");

foreach (var audioPath in audioPaths)
{
    Console.WriteLine();
    Console.WriteLine("========================================");
    Console.WriteLine($"Audio: {audioPath}");

    var fileInfo = new FileInfo(audioPath);

    using (var reader = new WaveFileReader(audioPath))
    {
        Console.WriteLine($"File Size: {fileInfo.Length:N0} bytes");
        Console.WriteLine($"Duration: {reader.TotalTime}");
        Console.WriteLine($"Sample Rate: {reader.WaveFormat.SampleRate} Hz");
        Console.WriteLine($"Channels: {reader.WaveFormat.Channels}");
        Console.WriteLine($"Bits Per Sample: {reader.WaveFormat.BitsPerSample}");
        Console.WriteLine($"Encoding: {reader.WaveFormat.Encoding}");
        Console.WriteLine($"Block Align: {reader.WaveFormat.BlockAlign}");

        if (reader.WaveFormat.Encoding != WaveFormatEncoding.Pcm
            || reader.WaveFormat.SampleRate != 16000
            || reader.WaveFormat.Channels != 1
            || reader.WaveFormat.BitsPerSample != 16)
        {
            Console.WriteLine(
                "WARNING: Audio does not match the expected " +
                "16kHz / 16-bit / mono PCM format.");
        }
    }

    using var processor = factory.CreateBuilder()
        .WithLanguage("ja")
        .Build();

    var stopwatch = Stopwatch.StartNew();
    var transcription = new System.Text.StringBuilder();

    Console.WriteLine();
    Console.WriteLine("Starting transcription...");

    await using (var audioStream = File.OpenRead(audioPath))
    {
        await foreach (var result in processor.ProcessAsync(audioStream))
        {
            Console.WriteLine(
                $"{result.Start} -> {result.End}: {result.Text}");

            transcription.Append(result.Text);
        }
    }

    stopwatch.Stop();

    Console.WriteLine();
    Console.WriteLine("Transcription Result:");
    Console.WriteLine(transcription.ToString().Trim());
    Console.WriteLine($"Elapsed: {stopwatch.Elapsed.TotalSeconds:F2} seconds");
    Console.WriteLine(
        $"Characters: {transcription.ToString().Trim().Length}");
    Console.WriteLine("Transcription completed.");
}

Console.WriteLine();
Console.WriteLine("All transcription jobs completed.");
