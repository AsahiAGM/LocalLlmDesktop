using LocalLlmDesktop.Services;
using System.Text;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("ERROR: This probe requires Windows.");
    return;
}

var recorder = new AudioRecorder();

Console.WriteLine("Audio Recorder Probe");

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
        if (!recorder.StartRecording())
        {
            Console.WriteLine("ERROR: Failed to start recording.");
            continue;
        }

        Console.WriteLine("Recording...");
        Console.WriteLine("Speak into the microphone.");
        Console.WriteLine("Press Enter to stop recording.");

        Console.ReadLine();

        var outputPath = await recorder.StopRecordingAsync(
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
        Console.WriteLine("Recording test completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"ERROR: {ex}");
    }
}

Console.WriteLine("Probe terminated.");