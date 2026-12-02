using System;
using System.Collections.Generic;
using Whisper.net;

namespace LocalLlmDesktop.Services;

public sealed class WhisperVadService : IVadService
{
    private readonly WhisperVadFactory _factory;
    private readonly WhisperVadProcessor _processor;
    private bool _disposed;

    public WhisperVadService(
        string modelPath,
        float threshold = 0.5f,
        int minSpeechDurationMs = 100)
    {
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            throw new ArgumentException(
                "VAD model path cannot be empty.",
                nameof(modelPath));
        }

        if (!System.IO.File.Exists(modelPath))
        {
            throw new System.IO.FileNotFoundException(
                "VAD model file was not found.",
                modelPath);
        }

        if (threshold is <= 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(threshold));
        }

        if (minSpeechDurationMs <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minSpeechDurationMs));
        }

        var factory = WhisperVadFactory.FromPath(modelPath);

        try
        {
            var processor = factory.CreateBuilder()
                .WithThreshold(threshold)
                .WithMinSpeechDuration(
                    TimeSpan.FromMilliseconds(minSpeechDurationMs))
                .Build();

            _factory = factory;
            _processor = processor;
        }
        catch
        {
            factory.Dispose();
            throw;
        }
    }

    public IReadOnlyList<Models.SpeechSegment> DetectSpeech(
        ReadOnlySpan<float> samples)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var segments = _processor.DetectSpeechNoReset(samples);

        var result = new List<Models.SpeechSegment>(segments.Count);

        foreach (var segment in segments)
        {
            result.Add(new Models.SpeechSegment(
                segment.Start,
                segment.End));
        }

        return result;
    }

    public void Reset()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _processor.ResetState();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _processor.Dispose();
        _factory.Dispose();

        _disposed = true;
    }
}