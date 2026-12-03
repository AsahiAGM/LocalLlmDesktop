
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class UserSettingsStoreTests
{
    [Fact]
    public void Load_returns_missing_when_file_does_not_exist()
    {
        // Arrange
        var settingsPath = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString(),
            "settings.json");

        var store = new UserSettingsStore(settingsPath);

        // Act
        var result = store.Load();

        // Assert
        Assert.False(result.Exists);
        Assert.Null(result.OllamaBaseUrl);
        Assert.Null(result.Error);
    }


    [Fact]
    public void Load_returns_settings_when_file_contains_valid_json()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """
                {
                    "ollamaBaseUrl": "http://127.0.0.1:11434/"
                }
                """);

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Equal(
                "http://127.0.0.1:11434/",
                result.OllamaBaseUrl);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_error_when_file_contains_invalid_json()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "{ invalid json");

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.OllamaBaseUrl);
            Assert.NotNull(result.Error);
            Assert.Contains("JSONを読み取れません", result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_error_when_file_is_empty()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "");

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.OllamaBaseUrl);
            Assert.NotNull(result.Error);
            Assert.Contains("JSONを読み取れません", result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_error_when_file_contains_json_null()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "null");

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.OllamaBaseUrl);
            Assert.NotNull(result.Error);
            Assert.Contains("内容が空です", result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_settings_when_json_has_no_ollama_base_url()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "{}");

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.OllamaBaseUrl);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_settings_when_ollama_base_url_is_empty()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """
                {
                    "ollamaBaseUrl": ""
                }
                """);

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Equal(string.Empty, result.OllamaBaseUrl);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_settings_when_ollama_base_url_is_null()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """
                {
                    "ollamaBaseUrl": null
                }
                """);

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.OllamaBaseUrl);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

        [Fact]
    public void BuildSettingsPath_returns_windows_path_when_windows_is_true()
    {
        // Arrange
        var localAppData = @"C:\Users\Test\AppData\Local";
        var xdgConfigHome = "/home/test/.config";
        var home = "/home/test";

        // Act
        var result = UserSettingsStore.BuildSettingsPath(
            windows: true,
            localAppData: localAppData,
            xdgConfigHome: xdgConfigHome,
            home: home);

        // Assert
        var expected = Path.Combine(
            localAppData,
            "LocalLlmDesktop",
            "settings.json");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildSettingsPath_returns_xdg_path_when_xdg_config_home_is_set()
    {
        // Arrange
        var localAppData = "/unused";
        var xdgConfigHome = "/home/test/.config";
        var home = "/home/test";

        // Act
        var result = UserSettingsStore.BuildSettingsPath(
            windows: false,
            localAppData: localAppData,
            xdgConfigHome: xdgConfigHome,
            home: home);

        // Assert
        var expected = Path.Combine(
            xdgConfigHome,
            "LocalLlmDesktop",
            "settings.json");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildSettingsPath_returns_home_config_path_when_xdg_config_home_is_not_set()
    {
        // Arrange
        var localAppData = "/unused";
        string? xdgConfigHome = null;
        var home = "/home/test";

        // Act
        var result = UserSettingsStore.BuildSettingsPath(
            windows: false,
            localAppData: localAppData,
            xdgConfigHome: xdgConfigHome,
            home: home);

        // Assert
        var expected = Path.Combine(
            home,
            ".config",
            "LocalLlmDesktop",
            "settings.json");

        Assert.Equal(expected, result);
    }

        [Fact]
    public void BuildSettingsPath_returns_home_config_path_when_xdg_config_home_is_empty()
    {
        // Arrange
        var localAppData = "/unused";
        string? xdgConfigHome = "";
        var home = "/home/test";

        // Act
        var result = UserSettingsStore.BuildSettingsPath(
            windows: false,
            localAppData: localAppData,
            xdgConfigHome: xdgConfigHome,
            home: home);

        // Assert
        var expected = Path.Combine(
            home,
            ".config",
            "LocalLlmDesktop",
            "settings.json");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildSettingsPath_returns_home_config_path_when_xdg_config_home_is_whitespace()
    {
        // Arrange
        var localAppData = "/unused";
        string? xdgConfigHome = "   ";
        var home = "/home/test";

        // Act
        var result = UserSettingsStore.BuildSettingsPath(
            windows: false,
            localAppData: localAppData,
            xdgConfigHome: xdgConfigHome,
            home: home);

        // Assert
        var expected = Path.Combine(
            home,
            ".config",
            "LocalLlmDesktop",
            "settings.json");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Load_returns_whisper_settings_when_valid_json_is_provided()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """
                {
                    "ollamaBaseUrl": "http://127.0.0.1:11434/",
                    "whisperModelPath": "STT_Models/ggml-large-v3-turbo.bin",
                    "whisperLanguage": "ja"
                }
                """);

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Equal(
                "http://127.0.0.1:11434/",
                result.OllamaBaseUrl);
            Assert.Equal(
                "STT_Models/ggml-large-v3-turbo.bin",
                result.WhisperModelPath);
            Assert.Equal("ja", result.WhisperLanguage);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_uses_default_whisper_language_when_not_specified()
    {
        // Arrange
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "{}");

            var store = new UserSettingsStore(settingsPath);

            // Act
            var result = store.Load();

            // Assert
            Assert.True(result.Exists);
            Assert.Null(result.WhisperModelPath);
            Assert.Equal("ja", result.WhisperLanguage);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_uses_default_whisper_language_when_null_is_provided()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """{"whisperLanguage": null}""");

            var store = new UserSettingsStore(settingsPath);

            var result = store.Load();

            Assert.Equal("ja", result.WhisperLanguage);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_uses_default_whisper_language_when_empty_string_is_provided()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """{"whisperLanguage": ""}""");

            var store = new UserSettingsStore(settingsPath);

            var result = store.Load();

            Assert.Equal("ja", result.WhisperLanguage);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_returns_vad_settings_when_valid_json_is_provided()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(
                settingsPath,
                """
                {
                    "vadModelPath": "STT_Models/ggml-silero-v6.2.0.bin",
                    "vadThreshold": 0.5,
                    "vadMinSpeechDurationMs": 100,
                    "vadRequiredSilenceDurationMs": 1500
                }
                """);

            var store = new UserSettingsStore(settingsPath);

            var result = store.Load();

            Assert.Equal(
                "STT_Models/ggml-silero-v6.2.0.bin",
                result.VadModelPath);
            Assert.Equal(0.5f, result.VadThreshold);
            Assert.Equal(100, result.VadMinSpeechDurationMs);
            Assert.Equal(1500, result.VadRequiredSilenceDurationMs);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_uses_default_vad_settings_when_not_specified()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, "{}");

            var store = new UserSettingsStore(settingsPath);

            var result = store.Load();

            Assert.Null(result.VadModelPath);
            Assert.Equal(0.5f, result.VadThreshold);
            Assert.Equal(100, result.VadMinSpeechDurationMs);
            Assert.Equal(1500, result.VadRequiredSilenceDurationMs);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }
    [Fact]
    public void LoadOrCreate_creates_default_settings_when_file_does_not_exist()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        try
        {
            var store = new UserSettingsStore(settingsPath);

            var result = store.LoadOrCreate();

            Assert.True(File.Exists(settingsPath));
            Assert.True(result.Exists);
            Assert.Null(result.Error);
            Assert.Equal(
                OllamaEndpointResolver.DefaultBaseUrl,
                result.OllamaBaseUrl);
            Assert.Null(result.WhisperModelPath);
            Assert.Null(result.VadModelPath);
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void LoadOrCreate_does_not_overwrite_existing_settings()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        Directory.CreateDirectory(tempDirectory);

        var settingsPath = Path.Combine(tempDirectory, "settings.json");

        const string originalJson =
            """{"ollamaBaseUrl":"http://127.0.0.1:11435/"}""";

        try
        {
            File.WriteAllText(settingsPath, originalJson);

            var store = new UserSettingsStore(settingsPath);

            var result = store.LoadOrCreate();

            Assert.Equal(
                "http://127.0.0.1:11435/",
                result.OllamaBaseUrl);
            Assert.Equal(originalJson, File.ReadAllText(settingsPath));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }
}
