using System;
using System.Collections.Generic;
using LocalLlmDesktop.Models;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class SpeechEndDetectorTests
{
    [Fact]
    public void Process_tracks_absolute_speech_range_across_frames()
    {
        var vad = new StubVadService(
            new[]
            {
                new SpeechSegment(
                    TimeSpan.FromMilliseconds(100),
                    TimeSpan.FromMilliseconds(300))
            },
            new[]
            {
                new SpeechSegment(
                    TimeSpan.FromMilliseconds(50),
                    TimeSpan.FromMilliseconds(200))
            });

        var detector = new SpeechEndDetector(
            vad,
            TimeSpan.FromSeconds(5));

        var frame = new byte[16000];

        Assert.False(detector.Process(frame));

        Assert.Equal(
            TimeSpan.FromMilliseconds(100),
            detector.SpeechStart);

        Assert.Equal(
            TimeSpan.FromMilliseconds(300),
            detector.SpeechEnd);

        Assert.False(detector.Process(frame));

        Assert.Equal(
            TimeSpan.FromMilliseconds(100),
            detector.SpeechStart);

        Assert.Equal(
            TimeSpan.FromMilliseconds(700),
            detector.SpeechEnd);

        detector.Reset();

        Assert.Null(detector.SpeechStart);
        Assert.Null(detector.SpeechEnd);
    }

    private sealed class StubVadService : IVadService
    {
        private readonly Queue<IReadOnlyList<SpeechSegment>> _results;

        public StubVadService(
            params IReadOnlyList<SpeechSegment>[] results)
        {
            _results = new Queue<IReadOnlyList<SpeechSegment>>(
                results);
        }

        public IReadOnlyList<SpeechSegment> DetectSpeech(
            ReadOnlySpan<float> samples)
        {
            return _results.Dequeue();
        }

        public void Reset()
        {
        }

        public void Dispose()
        {
        }
    }
}