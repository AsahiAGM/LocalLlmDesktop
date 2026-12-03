using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class VoiceModelAvailabilityTests
{
    [Fact]
    public void AreModelFilesAvailable_returns_true_when_both_files_exist()
    {
        var directory = CreateTemporaryDirectory();

        try
        {
            var whisperPath = Path.Combine(directory, "whisper.bin");
            var vadPath = Path.Combine(directory, "vad.bin");

            File.WriteAllText(whisperPath, "test");
            File.WriteAllText(vadPath, "test");

            var result = VoiceModelAvailability.AreModelFilesAvailable(
                whisperPath,
                vadPath);

            Assert.True(result);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AreModelFilesAvailable_returns_false_when_whisper_is_missing()
    {
        var directory = CreateTemporaryDirectory();

        try
        {
            var whisperPath = Path.Combine(directory, "whisper.bin");
            var vadPath = Path.Combine(directory, "vad.bin");

            File.WriteAllText(vadPath, "test");

            var result = VoiceModelAvailability.AreModelFilesAvailable(
                whisperPath,
                vadPath);

            Assert.False(result);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AreModelFilesAvailable_returns_false_when_vad_is_missing()
    {
        var directory = CreateTemporaryDirectory();

        try
        {
            var whisperPath = Path.Combine(directory, "whisper.bin");
            var vadPath = Path.Combine(directory, "vad.bin");

            File.WriteAllText(whisperPath, "test");

            var result = VoiceModelAvailability.AreModelFilesAvailable(
                whisperPath,
                vadPath);

            Assert.False(result);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AreModelFilesAvailable_returns_false_when_paths_are_null()
    {
        var result = VoiceModelAvailability.AreModelFilesAvailable(
            null,
            null);

        Assert.False(result);
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        return directory;
    }
}