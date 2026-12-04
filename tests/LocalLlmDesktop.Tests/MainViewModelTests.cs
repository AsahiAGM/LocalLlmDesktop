using LocalLlmDesktop.Models;
using LocalLlmDesktop.Services;
using LocalLlmDesktop.ViewModels;
using System;
using System.Net.Http;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using System.IO;
using System.Net;

namespace LocalLlmDesktop.Tests;

public class MainViewModelTests
{
    [Fact]
    public void Constructor_stores_configuration_warning()
    {
        var warning = "設定ファイルのURLが不正です。";

        var viewModel = new MainViewModel(
            new StubChatService(),
            configurationWarning: warning);

        Assert.Equal(warning, viewModel.ConfigurationWarning);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_normalizes_empty_warning_to_null(
        string? warning)
    {
        var viewModel = new MainViewModel(
            new StubChatService(),
            configurationWarning: warning);

        Assert.Null(viewModel.ConfigurationWarning);
    }

    [Fact]
    public void Warning_does_not_disable_message_sending()
    {
        var viewModel = new MainViewModel(
            new StubChatService(),
            configurationWarning: "設定URLが不正です。");

        viewModel.InputText = "Hello";

        Assert.True(viewModel.SendMessageCommand.CanExecute(null));
    }

    [Fact]
    public void Configuration_error_disables_message_sending()
    {
        var viewModel = new MainViewModel(
            new StubChatService(),
            configurationError: "設定エラーです。");

        viewModel.InputText = "Hello";

        Assert.False(viewModel.SendMessageCommand.CanExecute(null));
    }

    [Fact]
    public async Task Warning_remains_after_successful_message_sending()
    {
        const string warning = "設定ファイルのURLが不正です。";

        var viewModel = new MainViewModel(
            new StubChatService(),
            configurationWarning: warning);

        viewModel.InputText = "Hello";

        await viewModel.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(warning, viewModel.ConfigurationWarning);
        Assert.Equal("done.", viewModel.StatusText);
        Assert.Equal("Test response", viewModel.ResponseText);
        Assert.Equal(2, viewModel.Messages.Count);
    }

    [Fact]
    public async Task Switching_to_voice_mode_does_not_start_voice_input()
    {
        var voiceInput = new StubVoiceInputService();
        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput);

        viewModel.SwitchToVoiceInputCommand.Execute(null);

        Assert.True(viewModel.IsVoiceInputMode);
        Assert.False(viewModel.IsTextInputMode);
        Assert.Equal(0, voiceInput.RunCount);
        Assert.True(viewModel.StartVoiceInputCommand.CanExecute(null));

        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        Assert.Equal(1, voiceInput.RunCount);
        Assert.True(viewModel.IsVoiceInputRunning);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsVoiceInputRunning);
    }

    [Fact]
    public async Task Voice_transcription_is_sent_through_chat_service()
    {
        var voiceInput = new StubVoiceInputService();
        var chatService = new RecordingChatService();

        var viewModel = new MainViewModel(
            chatService,
            voiceInputService: voiceInput);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await voiceInput.EmitTranscriptionAsync("音声入力のテスト");

        // ChatServiceには送信時点のユーザーメッセージだけが渡される
        Assert.Single(chatService.ReceivedMessages);
        Assert.Equal("user", chatService.ReceivedMessages[0].Role);
        Assert.Equal("音声入力のテスト", chatService.ReceivedMessages[0].Content);

        // assistantの応答はMainViewModelのMessagesに追加される
        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("user", viewModel.Messages[0].Role);
        Assert.Equal("音声入力のテスト", viewModel.Messages[0].Content);
        Assert.Equal("assistant", viewModel.Messages[1].Role);
        Assert.Equal("Test response", viewModel.Messages[1].Content);

        Assert.Equal("発話待機中", viewModel.VoiceInputStatus);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Stop_voice_input_cancels_and_waits_for_service()
    {
        var voiceInput = new StubVoiceInputService();
        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);

        Assert.True(voiceInput.CancellationRequested);
        Assert.False(viewModel.IsVoiceInputRunning);
        Assert.Equal("停止しました", viewModel.VoiceInputStatus);
    }

    [Fact]
    public async Task Switching_to_text_mode_waits_for_voice_input_to_stop()
    {
        var voiceInput = new StubVoiceInputService();
        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await viewModel.SwitchToTextInputCommand.ExecuteAsync(null);

        Assert.True(voiceInput.CancellationRequested);
        Assert.False(viewModel.IsVoiceInputRunning);
        Assert.False(viewModel.IsVoiceInputMode);
        Assert.True(viewModel.IsTextInputMode);
    }

    private sealed class StubChatService : IChatService
    {
        public Task<string> GenerateResponseAsync(
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult("Test response");
        }
    }

    [Fact]
    public async Task Stopping_voice_input_does_not_cancel_chat_response()
    {
        var voiceInput = new StubVoiceInputService();
        var chatService = new BlockingChatService();

        var viewModel = new MainViewModel(
            chatService,
            voiceInputService: voiceInput);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        var transcriptionTask =
            voiceInput.EmitTranscriptionAsync("停止テスト");

        await chatService.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        // 音声入力だけを停止する
        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsVoiceInputRunning);

        // Ollamaの応答はまだ返していない
        Assert.False(chatService.Response.Task.IsCompleted);

        // Ollamaの応答を返す
        chatService.Response.SetResult("継続された応答");

        try
        {
            await transcriptionTask;
        }
        catch (OperationCanceledException)
        {
            // 音声入力側の待機だけがキャンセルされた場合は正常
        }

        // チャット処理の完了を待つ
        await viewModel.ShutdownVoiceInputAsync();

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("停止テスト", viewModel.Messages[0].Content);
        Assert.Equal("継続された応答", viewModel.Messages[1].Content);
    }

    [Fact]
    public async Task Voice_transcription_generates_audio_after_chat_response()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService();
        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox);

        // ストリーミング方式への変更により削除
        // byte[]? generatedAudio = null;
        // viewModel.AudioGenerated += audio => generatedAudio = audio;

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await voiceInput.EmitTranscriptionAsync("音声合成のテスト");

        Assert.Equal(1, voicevox.CallCount);
        //Assert.Equal(voicevox.AudioData, generatedAudio);
        Assert.Equal("音声データ生成完了", viewModel.VoiceOutputStatus);

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("Test response", viewModel.Messages[1].Content);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Text_input_does_not_generate_voice_response()
    {
        var voicevox = new StubVoicevoxService();

        var viewModel = new MainViewModel(
            new StubChatService(),
            voicevoxService: voicevox);

        viewModel.InputText = "テキスト入力のテスト";

        await viewModel.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(0, voicevox.CallCount);
        Assert.Equal("待機中", viewModel.VoiceOutputStatus);

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("Test response", viewModel.Messages[1].Content);
    }

    [Fact]
    public async Task Voicevox_failure_does_not_fail_chat_response()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService
        {
            ExceptionToThrow = new HttpRequestException("接続できません")
        };

        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await voiceInput.EmitTranscriptionAsync("接続失敗のテスト");

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("Test response", viewModel.Messages[1].Content);
        Assert.Contains("音声合成エラー", viewModel.VoiceOutputStatus);
        Assert.Equal("done.", viewModel.StatusText);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Voice_response_is_played_after_synthesis()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService();
        var playback = new StubAudioPlaybackService();

        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox,
            audioPlaybackService: playback);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await voiceInput.EmitTranscriptionAsync("音声再生のテスト");

        Assert.Equal(1, voicevox.CallCount);
        Assert.Equal(1, playback.CallCount);
        Assert.Equal(voicevox.AudioData, playback.ReceivedAudioData);
        Assert.Equal("再生完了", viewModel.VoicePlaybackStatus);

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("Test response", viewModel.Messages[1].Content);
        Assert.Equal("done.", viewModel.StatusText);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Playback_failure_does_not_fail_chat_response()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService();
        var playback = new StubAudioPlaybackService
        {
            ExceptionToThrow = new InvalidOperationException(
                "再生デバイスを利用できません")
        };

        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox,
            audioPlaybackService: playback);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await voiceInput.EmitTranscriptionAsync("再生失敗のテスト");

        Assert.Equal(1, voicevox.CallCount);
        Assert.Equal(1, playback.CallCount);
        Assert.Contains("再生エラー", viewModel.VoicePlaybackStatus);

        Assert.Equal(2, viewModel.Messages.Count);
        Assert.Equal("Test response", viewModel.Messages[1].Content);
        Assert.Equal("done.", viewModel.StatusText);

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Switching_to_text_mode_does_not_cancel_voice_response_already_sent()
    {
        var voiceInput = new StubVoiceInputService();
        var chatService = new BlockingChatService();
        var voicevox = new StubVoicevoxService();
        var playback = new StubAudioPlaybackService();

        var viewModel = new MainViewModel(
            chatService,
            voiceInputService: voiceInput,
            voicevoxService: voicevox,
            audioPlaybackService: playback);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        var transcriptionTask =
            voiceInput.EmitTranscriptionAsync("モード切替テスト");

        await chatService.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await viewModel.SwitchToTextInputCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsTextInputMode);
        Assert.False(viewModel.IsVoiceInputRunning);

        chatService.Response.SetResult("継続された応答");

        try
        {
            await transcriptionTask;
        }
        catch (OperationCanceledException)
        {
            // 音声入力側の待機だけがキャンセルされた場合は正常
        }

        await viewModel.ShutdownVoiceInputAsync();

        Assert.Equal(1, voicevox.CallCount);
        Assert.Equal(1, playback.CallCount);
        Assert.Equal("再生完了", viewModel.VoicePlaybackStatus);
        Assert.Equal("継続された応答", viewModel.Messages[1].Content);
    }

    [Fact]
    public async Task Stopping_voice_input_does_not_cancel_audio_playback()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService();
        var playback = new BlockingAudioPlaybackService();

        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox,
            audioPlaybackService: playback);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        var transcriptionTask =
            voiceInput.EmitTranscriptionAsync("再生中停止テスト");

        await playback.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        await viewModel.StopVoiceInputCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsVoiceInputRunning);
        Assert.False(playback.Completion.Task.IsCompleted);

        playback.Completion.TrySetResult(true);

        try
        {
            await transcriptionTask;
        }
        catch (OperationCanceledException)
        {
            // 音声入力側の待機だけがキャンセルされた場合は正常
        }

        await viewModel.ShutdownVoiceInputAsync();

        Assert.Equal(1, playback.CallCount);
        Assert.Equal("再生完了", viewModel.VoicePlaybackStatus);
    }

    [Fact]
    public async Task Shutdown_waits_for_in_progress_audio_playback()
    {
        var voiceInput = new StubVoiceInputService();
        var voicevox = new StubVoicevoxService();
        var playback = new BlockingAudioPlaybackService();

        var viewModel = new MainViewModel(
            new StubChatService(),
            voiceInputService: voiceInput,
            voicevoxService: voicevox,
            audioPlaybackService: playback);

        viewModel.SwitchToVoiceInputCommand.Execute(null);
        viewModel.StartVoiceInputCommand.Execute(null);

        await voiceInput.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        var transcriptionTask =
            voiceInput.EmitTranscriptionAsync("終了処理テスト");

        await playback.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2));

        var shutdownTask = viewModel.ShutdownVoiceInputAsync();

        // 再生が完了していないため、終了処理も完了してはならない。
        Assert.False(shutdownTask.IsCompleted);

        playback.Completion.TrySetResult(true);

        await shutdownTask;

        try
        {
            await transcriptionTask;
        }
        catch (OperationCanceledException)
        {
            // 音声入力側の待機だけがキャンセルされた場合は正常。
        }

        Assert.Equal(1, playback.CallCount);
        Assert.Equal("再生完了", viewModel.VoicePlaybackStatus);
        Assert.False(viewModel.IsVoiceInputRunning);
    }

    // sealed classes

    private sealed class StubVoiceInputService : IVoiceInputService
    {
        private readonly TaskCompletionSource<bool> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private Func<string, CancellationToken, Task>? _onTranscription;
        private CancellationToken _cancellationToken;

        public int RunCount { get; private set; }

        public bool CancellationRequested { get; private set; }

        public TaskCompletionSource<bool> Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task RunAsync(
            Func<string, CancellationToken, Task> onTranscription,
            CancellationToken cancellationToken)
        {
            RunCount++;
            _onTranscription = onTranscription;
            _cancellationToken = cancellationToken;
            Started.TrySetResult(true);

            try
            {
                await _completion.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                CancellationRequested = true;
                throw;
            }
        }

        public Task EmitTranscriptionAsync(string text)
        {
            if (_onTranscription is null)
            {
                throw new InvalidOperationException(
                    "Voice input has not started.");
            }

            return _onTranscription(text, _cancellationToken);
        }
    }

    private sealed class RecordingChatService : IChatService
    {
        public List<ChatMessage> ReceivedMessages { get; } = new();

        public Task<string> GenerateResponseAsync(
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken = default)
        {
            ReceivedMessages.Clear();
            ReceivedMessages.AddRange(messages);

            return Task.FromResult("Test response");
        }
    }

    private sealed class BlockingChatService : IChatService
    {
        public TaskCompletionSource<bool> Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<string> Response { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string> GenerateResponseAsync(
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult(true);
            return Response.Task;
        }
    }

    private sealed class StubVoicevoxService : IVoicevoxService
    {
        public int CallCount { get; private set; }

        public byte[] AudioData { get; } = [1, 2, 3, 4];

        public Exception? ExceptionToThrow { get; init; }

        public Task<VoicevoxAudioStream> SynthesizeAsync(
            string text,
            CancellationToken cancellationToken = default)
        {
            CallCount++;

            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);

            var audioStream = new VoicevoxAudioStream(
                response,
                new MemoryStream(AudioData, writable: false));

            return Task.FromResult(audioStream);
        }
    }

    private sealed class StubAudioPlaybackService
    : IAudioPlaybackService
    {
        public int CallCount { get; private set; }

        public byte[]? ReceivedAudioData { get; private set; }

        public Exception? ExceptionToThrow { get; init; }

        public async Task PlayAsync(
            Stream audioStream,
            CancellationToken cancellationToken = default)
        {
            CallCount++;

            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            using var memoryStream = new MemoryStream();

            await audioStream.CopyToAsync(
                memoryStream,
                cancellationToken);

            ReceivedAudioData = memoryStream.ToArray();
        }
    }
    private sealed class BlockingAudioPlaybackService
    : IAudioPlaybackService
    {
        public int CallCount { get; private set; }

        public TaskCompletionSource<bool> Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PlayAsync(
            Stream audioStream,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            Started.TrySetResult(true);

            await Completion.Task.WaitAsync(cancellationToken);
        }
    }
}