
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LocalLlmDesktop.Services;
using LocalLlmDesktop.ViewModels;
using LocalLlmDesktop.Views;
using System;
using System.Net.Http;

namespace LocalLlmDesktop;

public partial class App : Application
{
    private HttpClient? _httpClient;
    private VoiceServiceInitializationResult? _voiceServiceInitializationResult;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settingsStore = new UserSettingsStore();
            var settings = settingsStore.LoadOrCreate();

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

            _voiceServiceInitializationResult =
                VoiceServiceInitializer.Initialize(
                    whisperModelPath,
                    settings.WhisperLanguage,
                    vadModelPath,
                    settings.VadThreshold,
                    settings.VadMinSpeechDurationMs);
            IVoiceInputService? voiceInputService = null;

            if (OperatingSystem.IsWindows() &&
                _voiceServiceInitializationResult.IsSuccess)
            {
                var requiredSilenceDuration =
                    settings.VadRequiredSilenceDurationMs > 0
                        ? TimeSpan.FromMilliseconds(
                            settings.VadRequiredSilenceDurationMs)
                        : TimeSpan.FromMilliseconds(1500);

                var audioRecorder = new AudioRecorder(
                    _voiceServiceInitializationResult.VadService!,
                    requiredSilenceDuration);

                voiceInputService = new VoiceInputService(
                    audioRecorder,
                    _voiceServiceInitializationResult.WhisperService!);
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
                chatService = new OllamaService(_httpClient);
                viewModel = new MainViewModel(
                    chatService,
                    configurationWarning: configurationWarning,
                    whisperModelPath: whisperModelPath,
                    vadModelPath: vadModelPath,
                    areVoiceModelFilesAvailable: areVoiceModelFilesAvailable,
                    voiceInputService: voiceInputService);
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
                    voiceInputService: voiceInputService);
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
                    Console.Error.WriteLine(
                        $"Application shutdown error: {ex}");
                }
                finally
                {
                    mainWindow.Close();
                }
            };

            desktop.Exit += (_, _) =>
            {
                try
                {
                    _voiceServiceInitializationResult?.Dispose();
                }
                finally
                {
                    _httpClient?.Dispose();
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
}
