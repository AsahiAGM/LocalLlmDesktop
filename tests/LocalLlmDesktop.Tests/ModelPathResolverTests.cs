using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class ModelPathResolverTests
{
    [Fact]
    public void ResolveWhisperModelPath_returns_existing_debug_model_path()
    {
        var result = ModelPathResolver.ResolveWhisperModelPath(
            null,
            "settings.json");

        Assert.NotNull(result);
        Assert.True(Path.IsPathRooted(result));
        Assert.True(File.Exists(result));
        Assert.EndsWith(
            Path.Combine("STT_Models", "ggml-large-v3-turbo.bin"),
            result);
    }

    [Fact]
    public void ResolveVadModelPath_returns_existing_debug_model_path()
    {
        var result = ModelPathResolver.ResolveVadModelPath(
            null,
            "settings.json");

        Assert.NotNull(result);
        Assert.True(Path.IsPathRooted(result));
        Assert.True(File.Exists(result));
        Assert.EndsWith(
            Path.Combine("STT_Models", "ggml-silero-v6.2.0.bin"),
            result);
    }
}