using System.IO;

namespace LocalLlmDesktop.Services;

public static class VoiceModelAvailability
{
    public static bool AreModelFilesAvailable(
        string? whisperModelPath,
        string? vadModelPath)
    {
        return !string.IsNullOrWhiteSpace(whisperModelPath)
            && !string.IsNullOrWhiteSpace(vadModelPath)
            && File.Exists(whisperModelPath)
            && File.Exists(vadModelPath);
    }
}