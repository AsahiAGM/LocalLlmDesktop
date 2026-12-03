using LocalLlmDesktop.Services;
using System.Text;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("ERROR: This probe requires Windows.");
    return;
}

var rootDirectory = Directory.GetCurrentDirectory();

var whisperModelPath = Path.GetFullPath(
    Path.Combine(
        rootDirectory,
        "STT_Models",
        "ggml-large-v3-turbo.bin"));

var vadModelPath = Path.GetFullPath(
    Path.Combine(
        rootDirectory,
        "STT_Models",
        "ggml-silero-v6.2.0.bin"));

if (!File.Exists(whisperModelPath))
{
    Console.WriteLine(
        $"ERROR: Whisper model not found: {whisperModelPath}");
    return;
}

if (!File.Exists(vadModelPath))
{
    Console.WriteLine(
        $"ERROR: VAD model not found: {vadModelPath}");
    return;
}

Console.WriteLine("Initializing WhisperService...");
using var whisperService = new WhisperService(whisperModelPath);

Console.WriteLine("Initializing WhisperVadService...");
using var vadService = new WhisperVadService(
    vadModelPath,
    threshold: 0.5f,
    minSpeechDurationMs: 100);

var recorder = new AudioRecorder(vadService);

Console.WriteLine("Audio Recorder + VAD + Whisper Probe");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("Press Enter to start recording, or q to quit.");

    var input = Console.ReadLine();

    if (string.Equals(input, "q", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    try
    {
        Console.WriteLine("Recording...");
        Console.WriteLine("Speak into the microphone.");
        Console.WriteLine("Recording stops after 1.5 seconds of silence.");

        var outputPath = await recorder.RecordUntilSilenceAsync(
            CancellationToken.None);

        var fileInfo = new FileInfo(outputPath);

        Console.WriteLine();
        Console.WriteLine("Recording stopped.");
        Console.WriteLine($"Output: {outputPath}");
        Console.WriteLine($"File size: {fileInfo.Length:N0} bytes");

        if (!fileInfo.Exists || fileInfo.Length <= 44)
        {
            Console.WriteLine("ERROR: WAV file is empty or incomplete.");
            continue;
        }

        using var stream = File.OpenRead(outputPath);
        using var reader = new BinaryReader(stream);

        var riff = Encoding.ASCII.GetString(reader.ReadBytes(4));
        reader.ReadInt32();
        var wave = Encoding.ASCII.GetString(reader.ReadBytes(4));

        if (riff != "RIFF" || wave != "WAVE")
        {
            Console.WriteLine("ERROR: Invalid WAV header.");
            continue;
        }

        Console.WriteLine("WAV header: Valid");

        Console.WriteLine();
        Console.WriteLine("Transcribing...");

        var transcription = await whisperService.TranscribeAsync(
            outputPath,
            CancellationToken.None);

        Console.WriteLine();
        Console.WriteLine("Recognition result:");
        Console.WriteLine(transcription);
        Console.WriteLine();
        Console.WriteLine("Transcription completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"ERROR: {ex}");
    }
}

Console.WriteLine("Probe terminated.");