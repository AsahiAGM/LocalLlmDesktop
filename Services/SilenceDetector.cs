using System;
using System.Buffers.Binary;

namespace LocalLlmDesktop.Services;

public sealed class SilenceDetector
{
    private readonly int _sampleRate;
    private readonly double _threshold;
    private readonly TimeSpan _requiredSilenceDuration;

    private TimeSpan _silenceDuration;
    private bool _speechDetected;
    public double LastRms { get; private set; }

    public SilenceDetector(
        int sampleRate = 16000,
        double threshold = 500,
        TimeSpan? requiredSilenceDuration = null)
    {
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        }

        if (threshold < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold));
        }

        _requiredSilenceDuration =
            requiredSilenceDuration ?? TimeSpan.FromSeconds(1.5);

        if (_requiredSilenceDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requiredSilenceDuration));
        }

        _sampleRate = sampleRate;
        _threshold = threshold;
    }

    public bool Process(ReadOnlySpan<byte> pcmData)
    {
        var sampleCount = pcmData.Length / sizeof(short);

        if (sampleCount == 0)
        {
            return false;
        }

        double sumOfSquares = 0;

        for (var i = 0; i < sampleCount; i++)
        {
            var offset = i * sizeof(short);
            var sample = BinaryPrimitives.ReadInt16LittleEndian(
                pcmData.Slice(offset, sizeof(short)));

            sumOfSquares += (double)sample * sample;
        }

        var rms = Math.Sqrt(sumOfSquares / sampleCount);
        LastRms = rms;

        if (rms > _threshold)
        {
            _speechDetected = true;
            _silenceDuration = TimeSpan.Zero;
            return false;
        }

        if (!_speechDetected)
        {
            return false;
        }

        var elapsed = TimeSpan.FromSeconds(
            (double)sampleCount / _sampleRate);

        _silenceDuration += elapsed;

        return _silenceDuration >= _requiredSilenceDuration;
    }

    public void Reset()
    {
        _silenceDuration = TimeSpan.Zero;
        _speechDetected = false;
    }
}