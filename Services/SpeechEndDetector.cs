using System;
using System.Buffers.Binary;
using LocalLlmDesktop.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace LocalLlmDesktop.Services;

public sealed class SpeechEndDetector
{
    private readonly IVadService _vadService;
    private readonly SpeechActivityTracker _activityTracker;
    private readonly int _frameSampleCount;
    private readonly float[] _frameBuffer;

    private int _bufferedSamples;

    internal TimeSpan? SpeechStart { get; private set; }
    internal TimeSpan? SpeechEnd { get; private set; }

    private readonly ILogger<SpeechEndDetector>? _logger;
    private int _processedFrameCount;
    private Stopwatch? _speechStopwatch;

    public SpeechEndDetector(
        IVadService vadService,
        TimeSpan? requiredSilenceDuration = null,
        int sampleRate = 16000,
        int frameDurationMs = 500,
        ILogger<SpeechEndDetector>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(vadService);
        _logger = logger;

        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        }

        if (frameDurationMs <= 0 ||
            (long)sampleRate * frameDurationMs % 1000 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameDurationMs));
        }

        _vadService = vadService;
        _activityTracker = new SpeechActivityTracker(
            requiredSilenceDuration);

        _frameSampleCount = sampleRate * frameDurationMs / 1000;
        _frameBuffer = new float[_frameSampleCount];
        _sampleRate = sampleRate;
    }

    private readonly int _sampleRate;

    public bool Process(ReadOnlySpan<byte> pcmData)
    {
        if (pcmData.Length % sizeof(short) != 0)
        {
            throw new ArgumentException(
                "PCM data must contain complete 16-bit samples.",
                nameof(pcmData));
        }

        for (var offset = 0; offset < pcmData.Length; offset += sizeof(short))
        {
            var sample = BinaryPrimitives.ReadInt16LittleEndian(
                pcmData.Slice(offset, sizeof(short)));

            _frameBuffer[_bufferedSamples++] = sample / 32768f;

            if (_bufferedSamples != _frameSampleCount)
            {
                continue;
            }

            var frameStart = TimeSpan.FromSeconds(
                (double)_processedFrameCount * _frameSampleCount / _sampleRate);

            var segments = _vadService.DetectSpeech(_frameBuffer);
            _processedFrameCount++;

            foreach (var segment in segments)
            {
                var absoluteStart = frameStart + segment.Start;
                var absoluteEnd = frameStart + segment.End;

                if (SpeechStart is null
                    || absoluteStart < SpeechStart.Value)
                {
                    SpeechStart = absoluteStart;
                }

                if (SpeechEnd is null
                    || absoluteEnd > SpeechEnd.Value)
                {
                    SpeechEnd = absoluteEnd;
                }
            }

            var blockDuration = TimeSpan.FromSeconds(
                (double)_frameSampleCount / _sampleRate);

            _bufferedSamples = 0;

            var wasSpeechDetected = _activityTracker.SpeechDetected;

            var speechEnded = _activityTracker.Process(
                segments,
                blockDuration);

            if (!wasSpeechDetected && _activityTracker.SpeechDetected)
            {
                _speechStopwatch = Stopwatch.StartNew();

                _logger?.LogInformation(
                    "Speech detected. FrameCount: {FrameCount}",
                    _processedFrameCount);
            }

            if (speechEnded)
            {
                _speechStopwatch?.Stop();

                _logger?.LogInformation(
                    "Speech ended. ElapsedMs: {ElapsedMilliseconds}, FrameCount: {FrameCount}, SilenceDuration: {SilenceDuration}",
                    _speechStopwatch?.ElapsedMilliseconds,
                    _processedFrameCount,
                    _activityTracker.SilenceDuration);

                return true;
            }
        }

        return false;
    }

    public void Reset()
    {
        Array.Clear(_frameBuffer);
        _bufferedSamples = 0;

        _vadService.Reset();
        _activityTracker.Reset();

        _processedFrameCount = 0;
        _speechStopwatch = null;

        SpeechStart = null;
        SpeechEnd = null;
    }
}