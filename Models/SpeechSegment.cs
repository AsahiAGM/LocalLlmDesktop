using System;

namespace LocalLlmDesktop.Models;

public sealed record SpeechSegment(
    TimeSpan Start,
    TimeSpan End);