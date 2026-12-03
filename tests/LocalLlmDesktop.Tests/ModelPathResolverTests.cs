using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class ModelPathResolverTests
{
    #if DEBUG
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
    #endif

    #if !DEBUG
    [Fact]
    public void ResolveWhisperModelPath_resolves_relative_path_from_settings_directory()
    {
        var settingsFilePath = Path.Combine(
            Path.GetTempPath(),
            "LocalLlmDesktopTests",
            "settings.json");

        var configuredPath = Path.Combine(
            "Models",
            "whisper.bin");

        var expected = Path.GetFullPath(
            Path.Combine(
                Path.GetDirectoryName(settingsFilePath)!,
                configuredPath));

        var result = ModelPathResolver.ResolveWhisperModelPath(
            configuredPath,
            settingsFilePath);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void ResolveVadModelPath_resolves_absolute_path()
    {
        var configuredPath = Path.GetFullPath(
            Path.Combine(
                Path.GetTempPath(),
                "vad.bin"));

        var result = ModelPathResolver.ResolveVadModelPath(
            configuredPath,
            "settings.json");

        Assert.Equal(configuredPath, result);
    }

    [Fact]
    public void ResolveWhisperModelPath_returns_null_when_path_is_null()
    {
        var result = ModelPathResolver.ResolveWhisperModelPath(
            null,
            "settings.json");

        Assert.Null(result);
    }

    [Fact]
    public void ResolveVadModelPath_returns_null_when_path_is_whitespace()
    {
        var result = ModelPathResolver.ResolveVadModelPath(
            "   ",
            "settings.json");

        Assert.Null(result);
    }
    #endif
}