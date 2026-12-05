
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LocalLlmDesktop.Services;
using LocalLlmDesktop.ViewModels;
using LocalLlmDesktop.Views;
using System;
using System.IO;
using System.Net.Http;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop;

public partial class App : Application
{
    private HttpClient? _httpClient;
    private HttpClient? _voicevoxHttpClient;
    private VoiceServiceInitializationResult? _voiceServiceInitializationResult;
    private ILoggerFactory? _loggerFactory;
    private ILogger<App>? _logger;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _loggerFactory = AppLogging.CreateLoggerFactory();
            _logger = _loggerFactory.CreateLogger<App>();

            _logger.LogInformation("Application starting.");

            var settingsStore = new UserSettingsStore();
            var settings = settingsStore.LoadOrCreate();

            _voicevoxHttpClient = new HttpClient
            {
                BaseAddress = new Uri("http://127.0.0.1:50021/"),
                Timeout = TimeSpan.FromSeconds(60)
            };

            var voicevoxLogger =
                _loggerFactory.CreateLogger<VoicevoxService>();

            // キャラクターの指定箇所。VOICEVOXのAPIのJSONを参照
            IVoicevoxService voicevoxService = new VoicevoxService(
                _voicevoxHttpClient,
                speakerId: 8,
                logger: voicevoxLogger);

            var resolution = ResolveOllamaEndpoint(settings);

            var whisperModelPath = ModelPathResolver.ResolveWhisperModelPath(
                settings.WhisperModelPath,
                settingsStore.SettingsFilePath);

            var vadModelPath = ModelPathResolver.ResolveVadModelPath(
                settings.VadModelPath,
                settingsStore.SettingsFilePath);

            var areVoiceModelFilesAvailable =
                VoiceModelAvailability.AreModelFilesAvailable(
                    whisperModelPath,
                    vadModelPath);

            var whisperLogger =
                _loggerFactory.CreateLogger<WhisperService>();

            _voiceServiceInitializationResult =
                VoiceServiceInitializer.Initialize(
                    whisperModelPath,
                    settings.WhisperLanguage,
                    vadModelPath,
                    settings.VadThreshold,
                    settings.VadMinSpeechDurationMs,
                    whisperLogger: whisperLogger);

            IVoiceInputService? voiceInputService = null;

            if (OperatingSystem.IsWindows() &&
                _voiceServiceInitializationResult.IsSuccess)
            {
                var requiredSilenceDuration =
                    settings.VadRequiredSilenceDurationMs > 0
                        ? TimeSpan.FromMilliseconds(
                            settings.VadRequiredSilenceDurationMs)
                        : TimeSpan.FromMilliseconds(1500);

                var speechEndDetectorLogger =
                    _loggerFactory.CreateLogger<SpeechEndDetector>();

                var audioRecorderLogger =
                    _loggerFactory.CreateLogger<AudioRecorder>();

                var diagnosticCopy = CreateAudioDiagnosticCopy(_logger);

                var audioRecorder = new AudioRecorder(
                    _voiceServiceInitializationResult.VadService!,
                    requiredSilenceDuration,
                    speechEndDetectorLogger,
                    diagnosticCopy);

                var voiceInputLogger =
                    _loggerFactory.CreateLogger<VoiceInputService>();

                voiceInputService = new VoiceInputService(
                    audioRecorder,
                    _voiceServiceInitializationResult.WhisperService!,
                    voiceInputLogger);
            }

            IAudioPlaybackService? audioPlaybackService = null;

            if (OperatingSystem.IsWindows())
            {
                var audioPlaybackLogger =
                    _loggerFactory.CreateLogger<AudioPlaybackService>();

                audioPlaybackService = new AudioPlaybackService(
                    logger: audioPlaybackLogger);
            }

            var configurationWarning = resolution.Warning;

            if (!string.IsNullOrWhiteSpace(
                _voiceServiceInitializationResult.Error))
            {
                configurationWarning =
                    string.IsNullOrWhiteSpace(configurationWarning)
                        ? _voiceServiceInitializationResult.Error
                        : $"{configurationWarning}{Environment.NewLine}" +
                        _voiceServiceInitializationResult.Error;
            }

            IChatService chatService;
            MainViewModel viewModel;

            if (resolution.IsSuccess)
            {
                _httpClient = OllamaHttpClientFactory.Create(resolution.BaseAddress!);

                var ollamaLogger =
                    _loggerFactory!.CreateLogger<OllamaService>();

                chatService = new OllamaService(
                    _httpClient,
                    ollamaLogger);

                viewModel = new MainViewModel(
                    chatService,
                    configurationWarning: configurationWarning,
                    whisperModelPath: whisperModelPath,
                    vadModelPath: vadModelPath,
                    areVoiceModelFilesAvailable: areVoiceModelFilesAvailable,
                    voiceInputService: voiceInputService,
                    voicevoxService: voicevoxService,
                    audioPlaybackService: audioPlaybackService);
            }
            else
            {
                chatService = new UnavailableChatService(resolution.Error!);
                viewModel = new MainViewModel(
                    chatService,
                    configurationError: resolution.Error,
                    configurationWarning: configurationWarning,
                    whisperModelPath: whisperModelPath,
                    vadModelPath: vadModelPath,
                    areVoiceModelFilesAvailable: areVoiceModelFilesAvailable,
                    voiceInputService: voiceInputService,
                    voicevoxService: voicevoxService,
                    audioPlaybackService: audioPlaybackService);
            }

            var mainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            var isClosingAfterVoiceShutdown = false;

            mainWindow.Closing += async (_, e) =>
            {
                if (isClosingAfterVoiceShutdown)
                {
                    return;
                }

                // 音声入力の有無にかかわらず、終了処理を待つ
                e.Cancel = true;
                isClosingAfterVoiceShutdown = true;

                try
                {
                    await viewModel.ShutdownVoiceInputAsync();
                }
                catch (Exception ex)
                {
                    // 終了処理で例外が発生してもウィンドウを閉じられるようにする
                    _logger?.LogError(
                        ex,
                        "Application shutdown error.");
                }
                finally
                {
                    mainWindow.Close();
                }
            };

            desktop.Exit += (_, _) =>
            {
                _logger?.LogInformation("Application stopping.");

                try
                {
                    _voiceServiceInitializationResult?.Dispose();
                }
                finally
                {
                    try
                    {
                        _httpClient?.Dispose();
                    }
                    finally
                    {
                        try
                        {
                            _voicevoxHttpClient?.Dispose();
                        }
                        finally
                        {
                            _loggerFactory?.Dispose();
                        }
                    }
                }
            };

            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static OllamaEndpointResolution ResolveOllamaEndpoint(
        UserSettingsLoadResult settings)
    {
        var commandLine = Environment.GetCommandLineArgs();
        var args = commandLine.Length > 0
            ? commandLine[1..]
            : [];
        var environmentValue = Environment.GetEnvironmentVariable(
            OllamaEndpointResolver.EnvironmentVariableName);

        return OllamaEndpointResolver.Resolve(
            args,
            environmentValue,
            settings);
    }

    private static Action<string, string>? CreateAudioDiagnosticCopy(
    ILogger? logger)
    {
        var directory = Environment.GetEnvironmentVariable(
            "LOCALLLMDESKTOP_AUDIO_DIAGNOSTICS_DIR");

        if (string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        return (sourcePath, suffix) =>
        {
            try
            {
                Directory.CreateDirectory(directory);

                var sourceName = Path.GetFileNameWithoutExtension(
                    sourcePath);

                var destinationPath = Path.Combine(
                    directory,
                    $"{sourceName}-{suffix}.wav");

                File.Copy(
                    sourcePath,
                    destinationPath,
                    overwrite: false);

                logger?.LogInformation(
                    "Audio diagnostic copy saved. Stage: {Stage}, Path: {Path}",
                    suffix,
                    destinationPath);
            }
            catch (Exception ex)
            {
                // Diagnostic failure must not interrupt normal audio input.
                logger?.LogWarning(
                    ex,
                    "Failed to save audio diagnostic copy. Stage: {Stage}",
                    suffix);
            }
        };
    }
}
