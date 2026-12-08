
# Architecture

## 1. Document Purpose

This document defines the actual architecture of LocalLlmDesktop.

It is the authoritative reference for:

- Project structure
- Technology stack and dependencies
- Component responsibilities
- Dependency direction
- Application initialization and lifecycle
- External service integration
- Architectural boundaries

This document describes the implemented system, not the future development plan.

### Maintenance Rules

- Update this document only when the actual architecture, dependencies, or component responsibilities change.
- Do not record individual development tasks or implementation history here.
- Do not describe planned features as implemented features.
- When implementation and documentation disagree, verify the source code and update this document to match the actual implementation.
- Long-term development priorities and phase order belong to `Roadmap.md`.
- The active Step and Task sequence belong to `Plan.md`.
- Historical decisions and implementation records belong to `development_log.md`.

---

## 2. Project Overview

LocalLlmDesktop is a Windows desktop application developed with C#, .NET 10, and Avalonia UI.

Its primary purpose is to provide a desktop interface for interacting with a locally hosted language model through Ollama.

The application also integrates voice input and voice output:

- Speech recognition: Whisper.net
- Voice activity detection: Silero VAD through the Whisper.net runtime integration
- Audio recording: NAudio
- Speech synthesis: VOICEVOX
- Audio playback: NAudio

Ollama and VOICEVOX are independent external processes. Their engines and model files are not bundled as application-managed inference components.

The application is responsible for coordinating these services and presenting their results to the user.

### Main Characteristics

- MVVM architecture
- Interface-based service abstraction
- Asynchronous communication
- Local configuration management
- File-based logging
- Automated unit testing with xUnit
- Local AI inference through Ollama
- Voice input and output integration

---

## 3. Technology Stack

| Technology | Responsibility |
|---|---|
| C# | Application implementation |
| .NET 10 | Runtime and application framework |
| Avalonia UI 12.1.6 | Desktop UI framework |
| CommunityToolkit.Mvvm 8.4.2 | Observable properties and commands |
| NAudio 3.3.0 | Audio recording and playback |
| Whisper.net 1.9.1 | Speech recognition integration |
| Whisper.net.Runtime 1.9.1 | Whisper native runtime |
| Whisper.net.Runtime.Cuda 1.9.1 | CUDA runtime integration |
| Serilog.Extensions.Logging 10.0.0 | Logging integration |
| Serilog.Sinks.File 7.0.0 | File logging |
| System.Text.Json | JSON serialization |
| HttpClient | HTTP communication |
| xUnit 2.9.3 | Unit testing |
| Microsoft.NET.Test.Sdk 17.14.1 | Test execution |

External services:

| Service | Responsibility |
|---|---|
| Ollama | Local LLM inference |
| VOICEVOX Engine | Japanese speech synthesis |

The application does not own the lifecycle of the external Ollama or VOICEVOX processes.

---

## 4. Project Structure

```text
LocalLlmDesktop/
│
├── Assets/
│   └── Application resources
│
├── Models/
│   └── Application and API data models
│
├── Services/
│   ├── Chat service abstraction and implementation
│   ├── Ollama endpoint resolution
│   ├── User settings management
│   ├── Whisper integration
│   ├── Voice activity detection
│   ├── Audio recording and processing
│   ├── VOICEVOX integration
│   ├── Audio playback
│   └── Logging and initialization support
│
├── ViewModels/
│   └── MainViewModel and presentation logic
│
├── Views/
│   ├── MainWindow
│   └── UI-related converters
│
├── tests/
│   └── LocalLlmDesktop.Tests/
│       └── Automated tests
│
├── tools/
│   └── development and diagnostic utilities
│
├── App.axaml
├── App.axaml.cs
├── Program.cs
├── ViewLocator.cs
└── LocalLlmDesktop.csproj
```

The directory descriptions above express logical responsibilities. Individual files may be added or reorganized without changing the overall architecture.

Test source files and development tool source files are excluded from the main application compilation through the project file.

---

## 5. Architectural Layers

### 5.1 View Layer

Location: `Views/`

Primary component:

- `MainWindow`

Responsibilities:

- Display the application interface.
- Bind UI elements to ViewModel properties.
- Forward user actions through commands.
- Display chat messages and service status.
- Avoid implementing application workflows directly in the View.

The View must not directly communicate with Ollama, Whisper, VOICEVOX, or audio devices.

### 5.2 ViewModel Layer

Location: `ViewModels/`

Primary component:

- `MainViewModel`

Responsibilities:

- Manage UI state.
- Manage conversation history.
- Handle user commands.
- Coordinate chat service operations.
- Coordinate voice input and output workflows.
- Update application status.
- Handle exceptions that must be reflected in the UI.
- Coordinate voice-input shutdown.

`MainViewModel` depends on service interfaces rather than directly constructing external service implementations.

The ViewModel must not contain low-level HTTP, audio-device, or speech-engine implementation details.

### 5.3 Service Layer

Location: `Services/`

Responsibilities:

- Implement external communication.
- Encapsulate audio processing.
- Encapsulate speech recognition and synthesis.
- Manage configuration loading and validation.
- Provide logging.
- Expose application-facing service interfaces.

Services should have clearly defined responsibilities and should not directly manipulate UI elements.

### 5.4 Model Layer

Location: `Models/`

Responsibilities:

- Represent application data.
- Represent messages exchanged with external APIs.
- Define serialization mappings where necessary.

Models should not contain UI workflow logic or external service lifecycle management.

### 5.5 Application Composition Root

Primary components:

- `Program.cs`
- `App.axaml.cs`

`App.axaml.cs` is the application composition root.

It is responsible for:

- Initializing logging.
- Loading user settings.
- Resolving the Ollama endpoint.
- Initializing external service clients.
- Initializing voice services.
- Constructing service implementations.
- Injecting service instances into `MainViewModel`.
- Creating the main window.
- Coordinating application shutdown.
- Disposing application-owned resources.

The current application uses explicit manual construction and dependency injection through constructors. It does not use a general-purpose DI container.

---

## 6. Service Responsibilities and Boundaries

### 6.1 Chat Service

Interface:

- `IChatService`

Implementation:

- `OllamaService`
- `UnavailableChatService`

`IChatService` defines the application-facing chat contract:

```csharp
Task<string> GenerateResponseAsync(
    IReadOnlyList<ChatMessage> messages,
    CancellationToken cancellationToken = default
);
```

`OllamaService` is responsible for:

- Creating Ollama chat requests.
- Serializing request data.
- Sending HTTP POST requests to `api/chat`.
- Checking HTTP response status.
- Deserializing response data.
- Returning the assistant message.
- Recording request execution logs.

The model name is currently hard-coded in `OllamaService` as:

`gemma4:e2b`

It is not currently exposed as a user setting.
The current chat request uses non-streaming mode.

`UnavailableChatService` provides a controlled failure implementation when the Ollama endpoint cannot be resolved.

The ViewModel must depend on `IChatService`, not on `OllamaService`.

### 6.2 Ollama Endpoint and Settings

Relevant components:

- `OllamaEndpointResolver`
- `OllamaEndpointResolution`
- `UserSettings`
- `UserSettingsLoadResult`
- `UserSettingsStore`
- `OllamaHttpClientFactory`

`UserSettingsStore` manages persistent user configuration.

On Windows, the settings file is stored at:

`%LOCALAPPDATA%/LocalLlmDesktop/settings.json`

The default Ollama endpoint is:

`http://127.0.0.1:11434/`

Endpoint resolution priority:

1. Command-line argument: `--ollama-base-url`
2. Environment variable: `LOCALLLM_OLLAMA_BASE_URL`
3. User settings: `ollamaBaseUrl`
4. Default endpoint

Invalid command-line or environment-variable values produce a configuration failure.

Invalid settings values fall back to the default endpoint with a warning.

Corrupt or unreadable settings also produce a controlled fallback with a warning.

The resolver accepts absolute HTTP and HTTPS URLs and normalizes the trailing slash.

`Program.cs` removes the application's own endpoint argument before passing the remaining arguments to Avalonia.

### 6.3 Speech Recognition

Relevant components:

- `IWhisperService`
- `WhisperService`
- `IVadService`
- `VoiceServiceInitializer`
- `VoiceServiceInitializationResult`
- `ModelPathResolver`
- `VoiceModelAvailability`

Whisper responsibilities:

- Load the speech recognition model.
- Configure the recognition language.
- Process recorded audio.
- Return recognized text.

VAD responsibilities:

- Detect speech activity.
- Detect speech termination.
- Provide speech-related information to the recording workflow.

Model paths are resolved by `ModelPathResolver`.

In Debug builds, the Whisper and VAD model paths are resolved from the project's `STT_Models` directory using fixed filenames:

- `ggml-large-v3-turbo.bin`
- `ggml-silero-v6.2.0.bin`

Configured model-path values are not used in Debug builds.

In non-Debug builds, model paths are obtained from user settings. Relative paths are resolved against the settings file directory.

Recognition language and VAD parameters are obtained from user settings, with application-defined defaults.

The current application initializes CUDA as the Whisper runtime library preference.


### 6.4 Voice Input and Audio Recording

Relevant components:

- `IVoiceInputService`
- `VoiceInputService`
- `IAudioRecorder`
- `AudioRecorder`
- `SpeechEndDetector`
- `SpeechActivityTracker`
- `WaveAudioTrimmer`


#### AudioRecorder

`AudioRecorder` is responsible for microphone recording and VAD processing.

Its responsibilities include:

- Capture microphone input through NAudio.
- Write captured audio to a temporary WAV file.
- Use PCM, 16 kHz, 16-bit, mono format.
- Queue captured PCM data for asynchronous VAD processing.
- Detect speech activity and speech termination.
- Wait for speech detection or the initial-silence timeout.
- Stop recording when the initial-silence timeout expires without speech.
- Wait for post-speech silence after speech has been detected.
- Coordinate recording shutdown and VAD queue completion.
- Obtain the final speech boundaries after VAD processing completes.
- Finalize the recording using the detected speech boundaries.
- Return the finalized recording file to the caller.

The VAD processing queue uses a bounded `Channel<byte[]>` with a single reader.

The recording workflow uses two independent silence-related durations:

| Setting | Default |
|---|---:|
| Initial-silence timeout | 10 seconds |
| Required post-speech silence duration | 1,500 ms |

The initial-silence timeout determines how long recording waits for the first detected speech activity.

When speech is not detected before this timeout, `AudioRecorder` stops recording and returns the original WAV file with `HasSpeech: false`.

When speech is detected, the initial-silence timeout no longer determines recording termination. The existing post-speech silence detection remains responsible for ending the recording.

Cancellation and VAD processing errors are handled separately from normal silence termination and propagate through the recording workflow.

`AudioRecorder.StopRecordingAsync()` waits for the recording-stopped event and delegates recording finalization to `FinalizeRecordingAfterProcessingAsync()`.

`FinalizeRecordingAfterProcessingAsync()` waits for the VAD processing task before accessing the detected speech boundaries. It then invokes `FinalizeRecordingFile()`.

`FinalizeRecordingFile()` defines the recording-finalization contract:

- When both speech boundaries are available, it invokes `WaveAudioTrimmer` with 200 ms leading and trailing padding.
- The original recording is deleted on a best-effort basis only after trimming succeeds.
- When both boundaries are unavailable, the original recording path is returned unchanged.
- An incomplete boundary pair is rejected.
- When trimming fails, the exception is propagated.

When finalization fails, `StopRecordingAsync()` attempts to delete the original recording because it will not be returned to the caller.

If cancellation is detected after finalization, the finalized file is also deleted on a best-effort basis.

The returned file is treated as a temporary file owned by the caller. In the current workflow, `VoiceInputService` is responsible for deleting it after transcription processing.

Optional diagnostic audio capture:

`App` can provide an optional diagnostic-copy callback to
`AudioRecorder`.

The diagnostic directory is configured through the
`LOCALLLMDESKTOP_AUDIO_DIAGNOSTICS_DIR` environment variable.

When configured, `AudioRecorder` invokes the callback:

- Before trimming, to preserve the original recording.
- After finalization, to preserve the resulting WAV file.

Diagnostic-copy failures are logged as warnings and do not
interrupt the normal recording workflow.

Diagnostic capture is optional and is disabled when the
environment variable is not configured.

#### SpeechEndDetector

`SpeechEndDetector` processes PCM audio frames through `IVadService`.

Its responsibilities include:

- Divide incoming PCM data into VAD processing frames.
- Detect speech segments.
- Track the earliest detected speech start.
- Track the latest detected speech end.
- Detect the end of a speech segment based on the configured silence duration.

The detected speech boundaries are maintained as `SpeechStart` and `SpeechEnd`.

These properties are internal and are accessed by `AudioRecorder` after the asynchronous VAD processing task has completed.

`AudioRecorder.StopRecordingAsync()` passes these boundaries to `FinalizeRecordingFile()` to determine whether the recording should be trimmed.

#### WaveAudioTrimmer

`WaveAudioTrimmer` is a WAV-processing utility invoked by `AudioRecorder.FinalizeRecordingFile()` when both speech boundaries are available.

Its responsibilities include:

- Validate input and output paths.
- Validate the speech range and padding.
- Validate the input WAV format.
- Calculate the audio range to retain.
- Align the selected range to complete PCM sample frames.
- Copy the selected audio data into a new WAV file.

Supported input format:

- PCM
- 16 kHz
- 16-bit
- Mono

The utility supports leading and trailing padding and clamps the selected range to the available audio boundaries.

The current recording workflow uses 200 ms of leading and trailing padding.

The output WAV file is returned by `AudioRecorder` and passed to `VoiceInputService`, which supplies it to Whisper.


#### VoiceInputService

`VoiceInputService` coordinates recording and speech recognition.

Its responsibilities include:

- Request audio recording through `IAudioRecorder`.
- Pass the returned audio file to `IWhisperService` only when `HasSpeech` is true.
- Skip transcription when `HasSpeech` is false.
- Deliver recognized text through the supplied callback.
- Handle cancellation and exceptions.
- Attempt to delete the temporary audio file after transcription processing.

The current implementation deletes the returned audio file in its `finally` block.

Consequently, the returned recording file is currently treated as a temporary file whose cleanup is owned by `VoiceInputService`.

#### Current Audio Input Flow

The current implementation follows this sequence:

1. `VoiceInputService` requests recording through `AudioRecorder`.
2. `AudioRecorder` captures microphone input.
3. Captured PCM data is written to the original WAV file.
4. PCM data is queued for asynchronous VAD processing.
5. `SpeechEndDetector` detects speech activity and tracks speech boundaries.
6. `AudioRecorder` waits for speech detection or the initial-silence timeout.
7. If speech is not detected before the initial-silence timeout, recording is stopped.
8. If speech is detected, `AudioRecorder` waits for the post-speech silence condition.
9. `AudioRecorder` waits for the recording-stopped event and VAD processing completion.
10. `AudioRecorder` obtains the final speech boundaries.
11. `AudioRecorder.FinalizeRecordingFile()` finalizes the recording.
12. When speech boundaries are available, `WaveAudioTrimmer` creates the trimmed WAV file.
13. When speech boundaries are unavailable, the original WAV file is returned.
14. `AudioRecorder` returns the recording result to the caller.
15. `VoiceInputService` checks the `HasSpeech` result.
16. When `HasSpeech` is false, `VoiceInputService` skips Whisper transcription and proceeds to temporary-file cleanup.
17. When `HasSpeech` is true, `VoiceInputService` passes the finalized recording file to `WhisperService`.
18. `VoiceInputService` attempts to delete the temporary file in its `finally` block.

The no-speech path returns the original recording without trimming.

The speech path retains the existing VAD-based trimming behavior and 200 ms leading and trailing padding.

### 6.5 Speech Synthesis

Relevant components:

- `IVoicevoxService`
- `VoicevoxService`
- `VoicevoxAudioStream`

Responsibilities:

- Send text to the VOICEVOX Engine.
- Request audio query parameters.
- Request streaming speech synthesis.
- Expose the returned audio stream.
- Maintain the lifetime of the HTTP response and stream.

The current engine endpoint is:

`http://127.0.0.1:50021/`

The current speaker ID is passed to `VoicevoxService` during application initialization and is currently hard-coded as `8` in `App.axaml.cs`.

It is not currently exposed as a user setting.

`VoicevoxService` does not own the lifetime of the external VOICEVOX process.

### 6.6 Audio Playback

Relevant components:

- `IAudioPlaybackService`
- `AudioPlaybackService`

Responsibilities:

- Receive synthesized audio streams.
- Play audio through NAudio `WaveOut` using the system's default audio output device.
- The application does not currently provide its own audio output device selection.
- Manage playback resources.
- Report playback completion or failure.

The playback implementation is created on Windows.

The ViewModel coordinates speech synthesis and playback, while the playback service handles the actual audio output.

### 6.7 Logging

Relevant components:

- `AppLogging`
- Microsoft.Extensions.Logging
- Serilog

Logging responsibilities:

- Record application lifecycle events.
- Record external service operations.
- Record execution duration where applicable.
- Record errors and exceptions.
- Support diagnosis without coupling services to UI status messages.

Logging must not be used as a substitute for appropriate exception handling.

---

## 7. Dependency Direction

The intended dependency direction is:

```text
Program
  |
  v
App (Composition Root)
  |
  +---- Settings / Endpoint Resolution
  |
  +---- External Service Construction
  |       |
  |       +---- Ollama
  |       +---- Whisper / VAD
  |       +---- VOICEVOX
  |       +---- Audio Playback
  |
  v
MainWindow
  |
  | Data Binding / Commands
  v
MainViewModel
  |
  +---- IChatService
  |
  +---- IVoiceInputService
  |
  +---- IVoicevoxService
  |
  +---- IAudioPlaybackService
```

The ViewModel coordinates application workflows through interfaces.

Concrete service implementations are constructed outside the ViewModel.

Service implementations may depend on lower-level libraries, HTTP clients, or native audio components.

Avoid introducing dependencies from the service layer back into the ViewModel or View.

---

## 8. Resource Ownership and Lifecycle

Application-level resources are constructed in `App.axaml.cs`.

Examples:

- Ollama HttpClient
- VOICEVOX HttpClient
- Logger factory
- Whisper/VAD initialization resources

The application is responsible for disposing resources that it owns.

The ViewModel is responsible for coordinating voice-input cancellation and waiting for relevant operations before shutdown.

The main window's closing workflow waits for voice-input shutdown before allowing the application to exit.

Streaming audio resources must be disposed after playback completes or fails.

Resource ownership must remain explicit. Do not introduce ambiguous shared ownership or dispose resources from multiple unrelated components.

---

## 9. Testing Architecture

Test project:

`tests/LocalLlmDesktop.Tests/`

Framework:

- xUnit
- Microsoft.NET.Test.Sdk

The test project references the application project.

Test responsibilities include:

- Endpoint resolution.
- Configuration loading and validation.
- Service behavior.
- Audio-processing edge cases.
- Streaming resource handling.
- Error and cancellation behavior.

The application project excludes files under `tests/**/*.cs` and `tools/**/*.cs` from its own compilation.

Unit tests should verify observable behavior through public interfaces and controlled test doubles wherever practical.

Tests must not require a running Ollama or VOICEVOX service unless explicitly designed as integration tests.

---

## 10. Architectural Constraints

The following rules apply to future implementation:

1. Keep UI presentation separate from application workflows.
2. Keep external API communication inside service implementations.
3. Prefer interface-based dependencies for ViewModel-facing services.
4. Keep configuration parsing and endpoint resolution outside the ViewModel.
5. Keep external process lifecycle management separate from application-owned HTTP clients.
6. Use asynchronous operations for potentially long-running external operations.
7. Propagate cancellation where the service contract supports it.
8. Dispose streams, HTTP responses, and other owned resources deterministically.
9. Avoid introducing unnecessary abstractions without a concrete architectural benefit.
10. Keep test code and diagnostic tools out of the production application compilation.
11. Preserve the default loopback-only Ollama endpoint unless a deliberate security review approves a change.
12. Do not introduce external network exposure of local inference services as an incidental side effect.

---

## 11. Out of Scope

This document does not define:

- The current Step's objectives.
- Long-term development priorities and phase order.
- The active Step and Task sequence.
- Future feature priorities.
- Individual implementation procedures.
- Detailed test execution results.
- Historical design discussions.

These belong to the following documents according to their respective responsibilities:

- `Roadmap.md`: Long-term development priorities and phase order.
- `Plan.md`: Current Step objectives and active Task sequence.
- `prompts/`: Role-specific procedures, responsibilities, and decision criteria.
- `prompt.md`: Shared AI behavior and project-wide operational rules.
- `documentManager.md`: Documentation structure, information ownership, and maintenance rules.
- `templates/`: Standardized formats for task, review, and documentation handoffs.
- `development_log.md`: Historical decisions, implementation records, and verification results.