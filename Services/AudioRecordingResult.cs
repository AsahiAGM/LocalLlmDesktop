namespace LocalLlmDesktop.Services;

public sealed record AudioRecordingResult(
    string AudioFilePath,
    bool HasSpeech);