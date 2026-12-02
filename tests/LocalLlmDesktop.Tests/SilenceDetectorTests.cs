using LocalLlmDesktop.Services;
using Xunit;

namespace LocalLlmDesktop.Tests;

public class SilenceDetectorTests
{
    [Fact]
    public void InitialSilence_ShouldNotTrigger()
    {
        var detector = new SilenceDetector();
        var silence = CreatePcm(8000, 0);

        Assert.False(detector.Process(silence));
    }

    [Fact]
    public void SilenceAfterSpeech_ShouldTrigger()
    {
        var detector = new SilenceDetector();

        var speech = CreatePcm(8000, 3000);
        var silence = CreatePcm(8000, 0);

        Assert.False(detector.Process(speech));
        Assert.False(detector.Process(silence));
        Assert.False(detector.Process(silence));
        Assert.True(detector.Process(silence));
    }

    [Fact]
    public void SpeechDuringSilence_ShouldResetTimer()
    {
        var detector = new SilenceDetector();

        var speech = CreatePcm(8000, 3000);
        var silence = CreatePcm(8000, 0);

        Assert.False(detector.Process(speech));
        Assert.False(detector.Process(silence));
        Assert.False(detector.Process(silence));

        Assert.False(detector.Process(speech));

        Assert.False(detector.Process(silence));
        Assert.False(detector.Process(silence));
        Assert.True(detector.Process(silence));
    }

    [Fact]
    public void Reset_ShouldClearSpeechDetection()
    {
        var detector = new SilenceDetector();

        var speech = CreatePcm(8000, 3000);
        var silence = CreatePcm(8000, 0);

        Assert.False(detector.Process(speech));

        detector.Reset();

        Assert.False(detector.Process(silence));
    }

    private static byte[] CreatePcm(int sampleCount, short value)
    {
        var buffer = new byte[sampleCount * sizeof(short)];

        for (var i = 0; i < sampleCount; i++)
        {
            var offset = i * sizeof(short);

            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        return buffer;
    }
}