using System;
using System.Collections.Generic;
using LocalLlmDesktop.Models;
using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class SpeechActivityTrackerTests
{
    private static readonly TimeSpan BlockDuration =
        TimeSpan.FromMilliseconds(500);

    [Fact]
    public void InitialSilence_ShouldNotTrigger()
    {
        var tracker = new SpeechActivityTracker();

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));
    }

    [Fact]
    public void SilenceAfterSpeech_ShouldTrigger()
    {
        var tracker = new SpeechActivityTracker(
            TimeSpan.FromSeconds(1.5));

        var speech = new List<SpeechSegment>
        {
            new(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(400))
        };

        Assert.False(tracker.Process(speech, BlockDuration));

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));

        Assert.True(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));
    }

    [Fact]
    public void SpeechDuringSilence_ShouldResetTimer()
    {
        var tracker = new SpeechActivityTracker(
            TimeSpan.FromSeconds(1.5));

        var speech = new List<SpeechSegment>
        {
            new(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(400))
        };

        var renewedSpeech = new List<SpeechSegment>
        {
            new(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(450))
        };

        Assert.False(tracker.Process(speech, BlockDuration));
        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));

        Assert.False(tracker.Process(renewedSpeech, BlockDuration));

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));

        Assert.True(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));
    }

    [Fact]
    public void Reset_ShouldClearSpeechState()
    {
        var tracker = new SpeechActivityTracker();

        var speech = new List<SpeechSegment>
        {
            new(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(400))
        };

        Assert.False(tracker.Process(speech, BlockDuration));

        tracker.Reset();

        Assert.False(tracker.Process(
            Array.Empty<SpeechSegment>(),
            BlockDuration));
    }
}