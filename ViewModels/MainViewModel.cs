
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LocalLlmDesktop.Services;
using LocalLlmDesktop.Models;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.ObjectModel;

namespace LocalLlmDesktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IChatService _chatService;
    private readonly string? _configurationError;
    public string? WhisperModelPath { get; }
    public string? VadModelPath { get; }
    public bool AreVoiceModelFilesAvailable { get; }

    [ObservableProperty]
    private string? _configurationWarning;
    public ObservableCollection<ChatMessage> Messages { get; } = new();
    private readonly IVoiceInputService? _voiceInputService;
    private CancellationTokenSource? _voiceInputCancellationTokenSource;
    private Task? _voiceInputTask;
    private TaskCompletionSource<bool>? _messageCompletionSource;

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string _responseText = string.Empty;

    [ObservableProperty]
    private string _statusText = "準備完了";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isVoiceInputMode;

    [ObservableProperty]
    private bool _isTextInputMode = true;

    [ObservableProperty]
    private bool _isVoiceInputRunning;

    [ObservableProperty]
    private string _voiceInputStatus = "待機中";

    private readonly IVoicevoxService? _voicevoxService;

    [ObservableProperty]
    private string _voiceOutputStatus = "待機中";

    public bool IsVoiceOutputAvailable =>
        _voicevoxService is not null;
    private readonly IAudioPlaybackService? _audioPlaybackService;

    [ObservableProperty]
    private string _voicePlaybackStatus = "待機中";

    public bool IsVoicePlaybackAvailable =>
        _audioPlaybackService is not null;

    // STEP22で再生サービスを接続するための通知, ストリーミング方式への変更のため削除
    //public event Action<byte[]>? AudioGenerated;

    public bool IsVoiceInputAvailable =>
        _voiceInputService is not null;

    public MainViewModel(
        IChatService chatService,
        string? configurationError = null,
        string? configurationWarning = null,
        string? whisperModelPath = null,
        string? vadModelPath = null,
        bool areVoiceModelFilesAvailable = false,
        IVoiceInputService? voiceInputService = null,
        IVoicevoxService? voicevoxService = null,
        IAudioPlaybackService? audioPlaybackService = null)
    {
        _chatService = chatService;
        _voiceInputService = voiceInputService;
        _voicevoxService = voicevoxService;
        _audioPlaybackService = audioPlaybackService;

        VoiceInputStatus = voiceInputService is null
            ? "音声入力を利用できません"
            : "待機中";

        VoiceOutputStatus = voicevoxService is null
            ? "音声合成を利用できません"
            : "待機中";

        VoicePlaybackStatus = audioPlaybackService is null
            ? "音声再生を利用できません"
            : "待機中";

        WhisperModelPath = whisperModelPath;
        VadModelPath = vadModelPath;
        AreVoiceModelFilesAvailable = areVoiceModelFilesAvailable;

        _configurationError = string.IsNullOrWhiteSpace(configurationError)
            ? null
            : configurationError;

        ConfigurationWarning = string.IsNullOrWhiteSpace(configurationWarning)
            ? null
            : configurationWarning;

        if (_configurationError is not null)
        {
            StatusText = _configurationError;
        }
    }

    partial void OnInputTextChanged(string value)
    {
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        SendMessageCommand.NotifyCanExecuteChanged();
        StartVoiceInputCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsVoiceInputModeChanged(bool value)
    {
        IsTextInputMode = !value;
        StartVoiceInputCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsVoiceInputRunningChanged(bool value)
    {
        StartVoiceInputCommand.NotifyCanExecuteChanged();
    }
    private bool CanSendMessage()
    {
        return _configurationError is null
            && !IsBusy
            && !string.IsNullOrWhiteSpace(InputText);
    }

    [RelayCommand(CanExecute = nameof(CanSendMessage))]
    private async Task SendMessageAsync()
    {
        var userMessage = InputText;
        var shouldGenerateVoiceResponse = IsVoiceInputMode;

        _messageCompletionSource = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        IsBusy = true;
        StatusText = "Generating...";

        try
        {
            Messages.Add(new ChatMessage
            {
               Role = "user",
               Content = userMessage                
            });

            ResponseText = await _chatService.GenerateResponseAsync(
                Messages 
            );

            Messages.Add(new ChatMessage
            {
               Role = "assistant",
               Content = ResponseText 
            });

            if (shouldGenerateVoiceResponse)
            {
                await GenerateVoiceResponseAsync(ResponseText);
            }
            StatusText = "done.";
        }
        catch (Exception ex)
        {
            ResponseText = string.Empty;
            StatusText = $"ERROR: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            _messageCompletionSource?.TrySetResult(true);
            _messageCompletionSource = null;
        }
    }

   private async Task GenerateVoiceResponseAsync(string text)
    {
        if (_voicevoxService is null)
        {
            VoiceOutputStatus = "音声合成を利用できません";
            return;
        }

        VoiceOutputStatus = "音声合成中";

        VoicevoxAudioStream audioStream;

        try
        {
            audioStream =
                await _voicevoxService.SynthesizeAsync(text);

            VoiceOutputStatus = "音声データ生成完了";
        }
        catch (Exception ex)
        {
            VoiceOutputStatus = $"音声合成エラー: {ex.Message}";
            return;
        }

        await using (audioStream)
        {
            if (_audioPlaybackService is null)
            {
                VoicePlaybackStatus = "音声再生を利用できません";
                return;
            }

            VoicePlaybackStatus = "再生中";

            try
            {
                await _audioPlaybackService.PlayAsync(
                    audioStream.ContentStream);

                VoicePlaybackStatus = "再生完了";
            }
            catch (Exception ex)
            {
                VoicePlaybackStatus = $"再生エラー: {ex.Message}";
            }
        }
    }
    private bool CanStartVoiceInput()
    {
        return _voiceInputService is not null
            && IsVoiceInputMode
            && !IsVoiceInputRunning
            && !IsBusy;
    }

    [RelayCommand(CanExecute = nameof(CanStartVoiceInput))]
    private void StartVoiceInput()
    {
        if (_voiceInputService is null)
        {
            return;
        }

        _voiceInputCancellationTokenSource =
            new CancellationTokenSource();

        IsVoiceInputRunning = true;
        VoiceInputStatus = "発話待機中";

        _voiceInputTask = RunVoiceInputAsync(
            _voiceInputCancellationTokenSource.Token);
    }

    private async Task RunVoiceInputAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await _voiceInputService!.RunAsync(
                HandleVoiceTranscriptionAsync,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Normal cancellation.
        }
        catch (Exception ex)
        {
            VoiceInputStatus = $"音声入力エラー: {ex.Message}";
        }
        finally
        {
            IsVoiceInputRunning = false;

            _voiceInputCancellationTokenSource?.Dispose();
            _voiceInputCancellationTokenSource = null;
            _voiceInputTask = null;
        }
    }

    private async Task HandleVoiceTranscriptionAsync(
        string transcription,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        InputText = transcription;
        VoiceInputStatus = "送信中";

        var sendTask = SendMessageAsync();

        try
        {
            await sendTask.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // 音声入力だけを停止する。
            // SendMessageAsync自体はキャンセルせず、応答処理を継続する。
            throw;
        }

        if (!cancellationToken.IsCancellationRequested)
        {
            VoiceInputStatus = "発話待機中";
        }
    }

    private async Task StopVoiceInputCoreAsync()
    {
        var cancellation = _voiceInputCancellationTokenSource;

        if (cancellation is null)
        {
            return;
        }

        cancellation.Cancel();

        var task = _voiceInputTask;

        if (task is not null)
        {
            await task;
        }

        VoiceInputStatus = "停止しました";
    }

    [RelayCommand]
    private Task StopVoiceInput()
    {
        return StopVoiceInputCoreAsync();
    }

    [RelayCommand]
    private void SwitchToVoiceInput()
    {
        IsVoiceInputMode = true;
    }

    [RelayCommand]
    private async Task SwitchToTextInputAsync()
    {
        await StopVoiceInputCoreAsync();
        IsVoiceInputMode = false;
    }

    public async Task ShutdownVoiceInputAsync()
    {
        await StopVoiceInputCoreAsync();

        var messageTask = _messageCompletionSource?.Task;

        if (messageTask is not null)
        {
            await messageTask;
        }
    }
}
