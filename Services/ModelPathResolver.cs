using System;
using System.IO;

namespace LocalLlmDesktop.Services;

public static class ModelPathResolver
{
    public static string? ResolveWhisperModelPath(
        string? configuredPath,
        string settingsFilePath)
    {
        return Resolve(
            configuredPath,
            settingsFilePath,
            "ggml-large-v3-turbo.bin");
    }

    public static string? ResolveVadModelPath(
        string? configuredPath,
        string settingsFilePath)
    {
        return Resolve(
            configuredPath,
            settingsFilePath,
            "ggml-silero-v6.2.0.bin");
    }

    private static string? Resolve(
        string? configuredPath,
        string settingsFilePath,
        string debugModelFileName)
    {
#if DEBUG
        var projectRoot = FindProjectRoot();

        if (projectRoot is null)
        {
            return null;
        }

        return Path.GetFullPath(
            Path.Combine(
                projectRoot,
                "STT_Models",
                debugModelFileName));
#else
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return null;
        }

        var path = configuredPath.Trim();

        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        var settingsDirectory = Path.GetDirectoryName(
            Path.GetFullPath(settingsFilePath));

        return Path.GetFullPath(
            Path.Combine(settingsDirectory!, path));
#endif
    }

#if DEBUG
    private static string? FindProjectRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var modelDirectory = Path.Combine(
                directory.FullName,
                "STT_Models");

            if (Directory.Exists(modelDirectory))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
#endif
}