using LocalLlmDesktop.Services;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class VoiceInputServiceTests
{
    [Fact]
    public async Task RunAsync_transcribes_audio_and_notifies_result()
    {
        var audioFilePath = Path.GetTempFileName();

        using var cancellation = new CancellationTokenSource();

        var recorder = new StubAudioRecorder(audioFilePath);
        var whisper = new StubWhisperService("テスト音声");

        var service = new VoiceInputService(
            recorder,
            whisper);

        string? receivedText = null;

        await service.RunAsync(
            (text, _) =>
            {
                receivedText = text;
                cancellation.Cancel();

                return Task.CompletedTask;
            },
            cancellation.Token);

        Assert.Equal("テスト音声", receivedText);
        Assert.Equal(1, recorder.RecordCount);
        Assert.Equal(1, whisper.TranscriptionCount);
        Assert.False(File.Exists(audioFilePath));
    }

    private sealed class StubAudioRecorder : IAudioRecorder
    {
        private readonly string _audioFilePath;

        public int RecordCount { get; private set; }

        public StubAudioRecorder(string audioFilePath)
        {
            _audioFilePath = audioFilePath;
        }

        public bool StartRecording() => true;

        public Task<string> RecordUntilSilenceAsync(
            CancellationToken cancellationToken)
        {
            RecordCount++;
            return Task.FromResult(_audioFilePath);
        }

        public Task<string> StopRecordingAsync(
            CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }
    }

    private sealed class StubWhisperService : IWhisperService
    {
        private readonly string _result;

        public int TranscriptionCount { get; private set; }

        public StubWhisperService(string result)
        {
            _result = result;
        }

        public Task<string> TranscribeAsync(
            string audioFilePath,
            CancellationToken cancellationToken)
        {
            TranscriptionCount++;
            return Task.FromResult(_result);
        }

        public void Dispose()
        {
        }
    }
}