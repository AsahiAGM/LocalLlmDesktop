
using System.Diagnostics;
using System.Text;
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

// アプリ本体と同様にCUDAランタイムのみを使用する。
RuntimeOptions.RuntimeLibraryOrder =
[
    RuntimeLibrary.Cuda
];

Console.WriteLine($"Model: {modelPath}");
Console.WriteLine("Language: ja");
Console.WriteLine("Initializing Whisper...");

using var factory = WhisperFactory.FromPath(modelPath);

Console.WriteLine($"Loaded Runtime: {RuntimeOptions.LoadedLibrary}");
Console.WriteLine("Runtime Information:");
Console.WriteLine(WhisperFactory.GetRuntimeInfo());
Console.WriteLine("Initialization completed.");

// アプリ本体と同じく、日本語のProcessorを使用する。
using var processor = factory.CreateBuilder()
    .WithLanguage("ja")
    .Build();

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

    var stopwatch = Stopwatch.StartNew();
    var transcription = new StringBuilder();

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

    var resultText = transcription.ToString().Trim();

    // WAVごとに認識結果を保存する。
    // 例: recording.wav -> recording.wav.transcript.txt
    var transcriptPath = $"{audioPath}.transcript.txt";

    File.WriteAllText(
        transcriptPath,
        resultText,
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    Console.WriteLine();
    Console.WriteLine("Transcription Result:");
    Console.WriteLine(resultText);
    Console.WriteLine($"Characters: {resultText.Length}");
    Console.WriteLine($"Elapsed: {stopwatch.Elapsed.TotalSeconds:F2} seconds");
    Console.WriteLine($"Transcript saved: {transcriptPath}");
    Console.WriteLine("Transcription completed.");
}

Console.WriteLine();
Console.WriteLine("All transcription jobs completed.");
