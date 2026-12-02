using LocalLlmDesktop.Services;
using System.Text;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("ERROR: This probe requires Windows.");
    return;
}

var modelPath = Path.GetFullPath(
    Path.Combine(
        Directory.GetCurrentDirectory(),
        "STT_Models",
        "ggml-large-v3-turbo.bin"));

if (!File.Exists(modelPath))
{
    Console.WriteLine($"ERROR: Whisper model not found: {modelPath}");
    return;
}

Console.WriteLine("Initializing WhisperService...");
Console.WriteLine($"Model: {modelPath}");

using var whisperService = new WhisperService(modelPath);

Console.WriteLine("WhisperService initialized.");

var recorder = new AudioRecorder();

Console.WriteLine("Audio Recorder + Whisper Service Probe");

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
        Console.WriteLine("Recording will stop after 1.5 seconds of silence.");

        var recordingTask = recorder.RecordUntilSilenceAsync(
            CancellationToken.None);

        while (!recordingTask.IsCompleted)
        {
            await Task.Delay(500);

            if (!recordingTask.IsCompleted)
            {
                Console.WriteLine($"RMS: {recorder.CurrentRms:F0}");
            }
        }

        var outputPath = await recordingTask;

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