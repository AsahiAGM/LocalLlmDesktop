using System;
using System.Collections.Generic;
using LocalLlmDesktop.Models;

namespace LocalLlmDesktop.Services;

public sealed class SpeechActivityTracker
{
    public bool SpeechDetected => _speechDetected;
    public TimeSpan SilenceDuration => _silenceDuration;

    private readonly TimeSpan _requiredSilenceDuration;

    private bool _speechDetected;
    private TimeSpan _silenceDuration;

    public SpeechActivityTracker(
        TimeSpan? requiredSilenceDuration = null)
    {
        _requiredSilenceDuration =
            requiredSilenceDuration ?? TimeSpan.FromSeconds(1.5);

        if (_requiredSilenceDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requiredSilenceDuration));
        }
    }

    public bool Process(
        IReadOnlyList<SpeechSegment> segments,
        TimeSpan blockDuration)
    {
        if (blockDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(blockDuration));
        }

        if (segments.Count > 0)
        {
            _speechDetected = true;

            var lastSpeechEnd = TimeSpan.Zero;

            foreach (var segment in segments)
            {
                if (segment.End > lastSpeechEnd)
                {
                    lastSpeechEnd = segment.End;
                }
            }

            _silenceDuration = blockDuration - lastSpeechEnd;

            if (_silenceDuration < TimeSpan.Zero)
            {
                _silenceDuration = TimeSpan.Zero;
            }

            return false;
        }

        if (!_speechDetected)
        {
            return false;
        }

        _silenceDuration += blockDuration;

        return _silenceDuration >= _requiredSilenceDuration;
    }

    public void Reset()
    {
        _speechDetected = false;
        _silenceDuration = TimeSpan.Zero;
    }
}