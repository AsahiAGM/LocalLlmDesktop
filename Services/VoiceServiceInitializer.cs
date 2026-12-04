using System;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

public sealed class VoiceServiceInitializationResult : IDisposable
{
    private bool _disposed;

    private VoiceServiceInitializationResult(
        IWhisperService? whisperService,
        IVadService? vadService,
        string? error)
    {
        WhisperService = whisperService;
        VadService = vadService;
        Error = error;
    }

    public IWhisperService? WhisperService { get; }

    public IVadService? VadService { get; }

    public string? Error { get; }

    public bool IsSuccess =>
        WhisperService is not null
        && VadService is not null
        && Error is null;

    internal static VoiceServiceInitializationResult Success(
        IWhisperService whisperService,
        IVadService vadService)
    {
        return new VoiceServiceInitializationResult(
            whisperService,
            vadService,
            null);
    }

    internal static VoiceServiceInitializationResult Failure(
        string error)
    {
        return new VoiceServiceInitializationResult(
            null,
            null,
            error);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            VadService?.Dispose();
        }
        finally
        {
            WhisperService?.Dispose();
            _disposed = true;
        }
    }
}

public static class VoiceServiceInitializer
{
    public static VoiceServiceInitializationResult Initialize(
        string? whisperModelPath,
        string whisperLanguage,
        string? vadModelPath,
        float vadThreshold,
        int vadMinSpeechDurationMs,
        Func<string, string, IWhisperService>? whisperFactory = null,
        Func<string, float, int, IVadService>? vadFactory = null,
        ILogger<WhisperService>? whisperLogger = null)
    {
        IWhisperService? whisperService = null;
        IVadService? vadService = null;

        whisperFactory ??= (path, language) =>
            new WhisperService(
                path,
                language,
                whisperLogger);

        vadFactory ??= static (path, threshold, duration) =>
            new WhisperVadService(path, threshold, duration);

        try
        {
            whisperService = whisperFactory(
                whisperModelPath ?? string.Empty,
                string.IsNullOrWhiteSpace(whisperLanguage)
                    ? "ja"
                    : whisperLanguage);

            vadService = vadFactory(
                vadModelPath ?? string.Empty,
                vadThreshold,
                vadMinSpeechDurationMs);

            return VoiceServiceInitializationResult.Success(
                whisperService,
                vadService);
        }
        catch (Exception ex)
        {
            try
            {
                vadService?.Dispose();
            }
            catch
            {
                // Preserve the original initialization exception.
            }

            try
            {
                whisperService?.Dispose();
            }
            catch
            {
                // Preserve the original initialization exception.
            }

            return VoiceServiceInitializationResult.Failure(
                $"音声サービスの初期化に失敗しました: {ex.Message}");
        }
    }
}