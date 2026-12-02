using System;
using System.Collections.Generic;
using LocalLlmDesktop.Models;

namespace LocalLlmDesktop.Services;

public interface IVadService : IDisposable
{
    IReadOnlyList<SpeechSegment> DetectSpeech(
        ReadOnlySpan<float> samples);

    void Reset();
}