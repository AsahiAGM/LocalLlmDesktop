using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LocalLlmDesktop.Services;

public sealed class UserSettings
{
    [JsonPropertyName("ollamaBaseUrl")]
    public string? OllamaBaseUrl { get; init; }

    [JsonPropertyName("whisperModelPath")]
    public string? WhisperModelPath { get; init; }

    [JsonPropertyName("whisperLanguage")]
    public string WhisperLanguage { get; init; } = "ja";
    [JsonPropertyName("vadModelPath")]
    public string? VadModelPath { get; init; }

    [JsonPropertyName("vadThreshold")]
    public float VadThreshold { get; init; } = 0.5f;

    [JsonPropertyName("vadMinSpeechDurationMs")]
    public int VadMinSpeechDurationMs { get; init; } = 100;

    [JsonPropertyName("vadRequiredSilenceDurationMs")]
    public int VadRequiredSilenceDurationMs { get; init; } = 1500;
}

public sealed class UserSettingsLoadResult
{
    private UserSettingsLoadResult(
        bool exists,
        string? ollamaBaseUrl,
        string? whisperModelPath,
        string whisperLanguage,
        string? vadModelPath,
        float vadThreshold,
        int vadMinSpeechDurationMs,
        int vadRequiredSilenceDurationMs,
        string? error)
    {
        Exists = exists;
        OllamaBaseUrl = ollamaBaseUrl;
        WhisperModelPath = whisperModelPath;
        WhisperLanguage = whisperLanguage;
        VadModelPath = vadModelPath;
        VadThreshold = vadThreshold;
        VadMinSpeechDurationMs = vadMinSpeechDurationMs;
        VadRequiredSilenceDurationMs = vadRequiredSilenceDurationMs;
        Error = error;
    }

    public bool Exists { get; }

    public string? OllamaBaseUrl { get; }
    public string? WhisperModelPath { get; }
    public string WhisperLanguage { get; }
    public string? VadModelPath { get; }
    public float VadThreshold { get; }
    public int VadMinSpeechDurationMs { get; }
    public int VadRequiredSilenceDurationMs { get; }

    public string? Error { get; }

    public static UserSettingsLoadResult Missing { get; } =
        new(false, null, null, "ja", null,0.5f,100,1500,null);

    public static UserSettingsLoadResult Loaded(
        string? ollamaBaseUrl,
        string? whisperModelPath = null,
        string whisperLanguage = "ja",
        string? vadModelPath = null,
        float vadThreshold = 0.5f,
        int vadMinSpeechDurationMs = 100,
        int vadRequiredSilenceDurationMs = 1500)
    {
        return new UserSettingsLoadResult(
            true,
            ollamaBaseUrl,
            whisperModelPath,
            whisperLanguage,
            vadModelPath,
            vadThreshold,
            vadMinSpeechDurationMs,
            vadRequiredSilenceDurationMs,
            null);
    }

    public static UserSettingsLoadResult Failed(string error)
    {
        return new UserSettingsLoadResult(
            true,
            null,
            null,
            "ja",
            null,
            0.5f,
            100,
            1500,
            error);
    }
}

public sealed class UserSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string _settingsPath;
    public string SettingsFilePath => _settingsPath;
    public UserSettingsStore()
        : this(GetDefaultSettingsPath())
    {
    }

    public UserSettingsStore(string settingsPath)
    {
        _settingsPath = settingsPath;
    }

    public UserSettingsLoadResult LoadOrCreate()
    {
        if (File.Exists(_settingsPath))
        {
            return Load();
        }

        try
        {
            var directory = Path.GetDirectoryName(_settingsPath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var settings = new UserSettings
            {
                OllamaBaseUrl = OllamaEndpointResolver.DefaultBaseUrl,
                WhisperModelPath = null,
                WhisperLanguage = "ja",
                VadModelPath =null,
                VadThreshold = 0.5f,
                VadMinSpeechDurationMs = 100,
                VadRequiredSilenceDurationMs = 1500
            };

            var options = new JsonSerializerOptions(JsonOptions)
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(settings, options);
            File.WriteAllText(_settingsPath, json);

            return Load();
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException)
        {
            return UserSettingsLoadResult.Failed(
                $"ユーザー設定ファイルを作成できません: {_settingsPath}");
        }
    }

    public UserSettingsLoadResult Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return UserSettingsLoadResult.Missing;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions);
            if (settings is null)
            {
                return UserSettingsLoadResult.Failed(
                    $"ユーザー設定ファイルの内容が空です: {_settingsPath}");
            }

            return UserSettingsLoadResult.Loaded(
                settings.OllamaBaseUrl,
                settings.WhisperModelPath,
                string.IsNullOrWhiteSpace(settings.WhisperLanguage)
                    ? "ja"
                    : settings.WhisperLanguage,
                settings.VadModelPath,
                settings.VadThreshold,
                settings.VadMinSpeechDurationMs,
                settings.VadRequiredSilenceDurationMs);
        }
        catch (JsonException)
        {
            return UserSettingsLoadResult.Failed(
                $"ユーザー設定ファイルのJSONを読み取れません: {_settingsPath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UserSettingsLoadResult.Failed(
                $"ユーザー設定ファイルを読み取れません: {_settingsPath}");
        }
    }

    public static string GetDefaultSettingsPath()
    {
        return BuildSettingsPath(
            OperatingSystem.IsWindows(),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    public static string BuildSettingsPath(
        bool windows,
        string localAppData,
        string? xdgConfigHome,
        string home)
    {
        if (windows)
        {
            return Path.Combine(localAppData, "LocalLlmDesktop", "settings.json");
        }

        if (!string.IsNullOrWhiteSpace(xdgConfigHome))
        {
            return Path.Combine(xdgConfigHome, "LocalLlmDesktop", "settings.json");
        }

        return Path.Combine(home, ".config", "LocalLlmDesktop", "settings.json");
    }
}
