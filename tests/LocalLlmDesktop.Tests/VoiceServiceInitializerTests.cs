using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LocalLlmDesktop.Models;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class VoiceServiceInitializerTests
{
    [Fact]
    public void Initialize_returns_success_when_both_services_are_created()
    {
        var whisper = new FakeWhisperService();
        var vad = new FakeVadService();

        string? receivedWhisperPath = null;
        string? receivedLanguage = null;
        string? receivedVadPath = null;
        float receivedThreshold = 0;
        int receivedDuration = 0;

        using var result = VoiceServiceInitializer.Initialize(
            "whisper.bin",
            "ja",
            "vad.bin",
            0.6f,
            200,
            (path, language) =>
            {
                receivedWhisperPath = path;
                receivedLanguage = language;
                return whisper;
            },
            (path, threshold, duration) =>
            {
                receivedVadPath = path;
                receivedThreshold = threshold;
                receivedDuration = duration;
                return vad;
            });

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);

        Assert.Same(whisper, result.WhisperService);
        Assert.Same(vad, result.VadService);

        Assert.Equal("whisper.bin", receivedWhisperPath);
        Assert.Equal("ja", receivedLanguage);
        Assert.Equal("vad.bin", receivedVadPath);
        Assert.Equal(0.6f, receivedThreshold);
        Assert.Equal(200, receivedDuration);
    }

    [Fact]
    public void Initialize_disposes_whisper_when_vad_creation_fails()
    {
        var whisper = new FakeWhisperService();

        var result = VoiceServiceInitializer.Initialize(
            "whisper.bin",
            "ja",
            "vad.bin",
            0.5f,
            100,
            (_, _) => whisper,
            (_, _, _) => throw new InvalidOperationException(
                "VAD initialization failed"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.WhisperService);
        Assert.Null(result.VadService);
        Assert.Contains("VAD initialization failed", result.Error);
        Assert.True(whisper.IsDisposed);

        result.Dispose();
    }

    [Fact]
    public void Initialize_does_not_create_vad_when_whisper_creation_fails()
    {
        var vadFactoryCalled = false;

        var result = VoiceServiceInitializer.Initialize(
            "whisper.bin",
            "ja",
            "vad.bin",
            0.5f,
            100,
            (_, _) => throw new InvalidOperationException(
                "Whisper initialization failed"),
            (_, _, _) =>
            {
                vadFactoryCalled = true;
                return new FakeVadService();
            });

        Assert.False(result.IsSuccess);
        Assert.False(vadFactoryCalled);
        Assert.Contains("Whisper initialization failed", result.Error);

        result.Dispose();
    }

    private sealed class FakeWhisperService : IWhisperService
    {
        public bool IsDisposed { get; private set; }

        public Task<string> TranscribeAsync(
            string audioFilePath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(string.Empty);
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    private sealed class FakeVadService : IVadService
    {
        public bool IsDisposed { get; private set; }

        public IReadOnlyList<SpeechSegment> DetectSpeech(
            ReadOnlySpan<float> samples)
        {
            return Array.Empty<SpeechSegment>();
        }

        public void Reset()
        {
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}