
# Plan

## 1. Current Step

**STEP25 - Voice Input Segmentation and Whisper Input Optimization**

Status: In Progress

TASK25-1 through TASK25-5 are completed.

STEP25 completion is pending the disposition of the
no-speech recording termination behavior described in Section 6.

### Objective

Apply VAD-detected speech boundaries to the WAV file passed to Whisper.

Remove unnecessary silence before and after speech while preserving natural pauses within a speech segment.

Improve Whisper input quality without redesigning the existing voice-input architecture.


## 2. Current Implementation State

The following points have been confirmed from the current source code and regression tests:

- `AudioRecorder` records microphone input as a temporary WAV file.
- The recording format is PCM, 16 kHz, 16-bit, mono.
- Captured PCM data is queued for asynchronous VAD processing.
- `SpeechEndDetector` tracks the earliest detected speech start and latest detected speech end.
- `AudioRecorder.StopRecordingAsync()` waits for recording shutdown.
- `AudioRecorder.FinalizeRecordingAfterProcessingAsync()` waits for VAD processing to complete before accessing speech boundaries.
- `AudioRecorder.FinalizeRecordingFile()` returns the original recording when no speech boundaries are available.
- When both speech boundaries are available, `WaveAudioTrimmer` creates a trimmed WAV file with 200 ms leading and trailing padding.
- `VoiceInputService` passes the finalized recording file to Whisper.
- `VoiceInputService` owns cleanup of the returned temporary recording file.
- The recording file remains available throughout transcription callback processing.
- Temporary-file cleanup is performed on successful processing, transcription failures, and cancellation.
- Recording finalization failures do not pass invalid or partial files to Whisper.
- Empty transcription results are handled without invoking the transcription callback.
- Regression tests verify temporary-file cleanup ownership and deletion behavior.

TASK25-1 through TASK25-4 have completed their implementation
and automated regression-test requirements.

TASK25-5 has completed the planned physical microphone and
Whisper runtime verification.

Runtime verification confirmed:

- Physical microphone recording.
- VAD-based automatic recording termination after detected speech.
- WAV trimming using the detected speech boundaries.
- Preservation of short pauses between speech segments.
- Recording immediately after recording startup.
- Japanese transcription through the Whisper CUDA runtime.

The recordings became shorter after trimming.

However, the runtime results do not establish that transcription
accuracy improved. Whisper recognition errors were observed
both before and after trimming.

The behavior when recording starts and no speech is ever detected
remains unresolved. See Section 6.

These statements distinguish source-level behavior, automated
test coverage, and actual runtime observations.

These statements describe the inspected implementation and verified automated test coverage, not the intended final behavior.


## 3. Scope

The current Step covers:

- Safe WAV trimming and output-file ownership.
- Speech range and padding calculations.
- Recording completion and VAD processing finalization.
- Handling recordings with no detected speech.
- Integration of trimmed WAV output into the recording workflow.
- Temporary file ownership and cleanup.
- Whisper input file handling.
- Cancellation and exception safety.
- Regression tests for audio segmentation.
- Runtime verification of recognition quality.

## 4. Development Principles

### 4.1 Preserve Existing Architecture

Keep the established separation between:

- VOICEVOX synthesis.
- Audio stream representation.
- Audio playback.
- Microphone recording and VAD processing.
- Whisper transcription.
- ViewModel workflow coordination.

Do not introduce new classes or interfaces unless a concrete testability or responsibility-boundary problem justifies them.

### 4.2 Preserve Audio Semantics

- Do not remove natural pauses inside a detected speech segment.
- Retain 200 ms of leading and trailing padding initially.
- Use the existing recording format: PCM, 16 kHz, 16-bit, mono.
- Preserve WAV structure and complete sample-frame boundaries.
- Do not change Whisper's no-speech threshold before comparing trimmed audio in runtime tests.

### 4.3 File Safety and Ownership

- Never overwrite an existing output file.
- A failed trim must not damage the input file.
- Cleanup may delete only a file created and owned by the current trim operation.
- Cleanup failure must not replace the original processing exception.
- Do not pass a partial or invalid output WAV to Whisper.
- Make ownership and deletion responsibility explicit when integrating temporary files.

### 4.4 Test Observable Behavior

Use deterministic WAV data and temporary directories.

Tests must verify externally observable outcomes, including:

- Output file contents.
- Existing file preservation.
- Input file preservation.
- Exception behavior.
- Temporary file cleanup.
- Sample-frame alignment.

Do not rely on incidental implementation call counts.

When a test fails, distinguish a production defect from an incorrect test expectation before changing either.

## 5. Task Sequence

### TASK25-1 - WaveAudioTrimmer Safety

Status: Completed

Scope:

- Prevent overwriting an existing destination file.
- Preserve an existing destination file when output creation fails.
- Ensure cleanup removes only a partial output created by the current operation.
- Preserve the original exception if cleanup also fails.
- Preserve the input file on every failure path.
- Retain existing range, padding, WAV-format, and sample-frame validation.

Implementation:

- Output creation uses `FileMode.CreateNew` to prevent overwriting an existing destination.
- The operation tracks whether it successfully created the output file.
- Failure cleanup deletes the output only when it was created by the current operation.
- Cleanup exceptions are suppressed so that the original processing exception is preserved.
- Existing input and output files are protected from unintended modification.

Verification:

- The regression test `Trim_does_not_overwrite_existing_output_file` verifies that an existing destination is preserved.
- The same test verifies that the input WAV remains unchanged.
- Debug test suite: 115/115 passed.
- Release test suite: 117/117 passed.
- Release application build: succeeded.

Acceptance criteria:

1. An existing output file is not overwritten or deleted.
2. A new output file is created only when the destination does not already exist.
3. A failed operation removes only its own partial output.
4. The input WAV remains unchanged on failure.
5. The original processing exception is not masked by cleanup failure.
6. Existing range, format, and frame-alignment tests pass.

All TASK25-1 implementation and verification requirements are considered complete.


### TASK25-2 - Recording Finalization Contract and Tests

Status: Completed

Implementation:

- Added `AudioRecorder.FinalizeRecordingFile()` as an internal finalization helper.
- Defined the behavior when both speech boundaries are unavailable.
- Defined the behavior when only one speech boundary is available.
- Applied 200 ms leading and trailing padding when a valid speech range is available.
- Delete the original recording only after trimming succeeds.
- Return the finalized WAV path to the caller.
- Preserve the original recording when trimming fails.
- Keep original-file deletion best-effort.

Behavioral contract:

1. When both speech boundaries are null, return the original recording path without creating a trimmed file.
2. When exactly one speech boundary is null, throw `InvalidOperationException`.
3. When both boundaries are available, create a trimmed WAV file using 200 ms leading and trailing padding.
4. Delete the original recording only after trimming has completed successfully.
5. When trimming fails, propagate the exception and preserve the original recording.
6. The caller is responsible for cleaning up the returned recording file.
7. Original-file deletion after successful trimming is best-effort and is not guaranteed if filesystem cleanup fails.

Tests:

- `FinalizeRecordingFile_trims_speech_range_and_deletes_original`
- `FinalizeRecordingFile_returns_original_when_speech_was_not_detected`
- `FinalizeRecordingFile_throws_when_only_one_speech_boundary_exists`
- `FinalizeRecordingFile_preserves_original_when_trimming_fails`

Verification:

- Debug test suite: 119/119 passed.
- Release test suite: 121/121 passed.
- Debug application build: succeeded.
- Release application build: succeeded.

Acceptance criteria:

1. A valid speech range produces a correctly formatted trimmed WAV file.
2. Leading and trailing padding are both 200 ms.
3. A recording without detected speech returns the original file.
4. An incomplete speech range is rejected.
5. Trimming failure does not delete or modify the original recording.
6. The original recording is deleted only after successful trimming.
7. The returned file contract is explicit.
8. Debug and Release test suites pass.
9. Debug and Release application builds succeed.

All TASK25-2 implementation and verification requirements are considered complete.

Limitations:

- The helper is not yet integrated into `StopRecordingAsync()`.
- The active Whisper input workflow still receives the original recording.
- Integration and end-to-end temporary-file ownership verification remain assigned to subsequent tasks.





### TASK25-3 - Integrate Trimming into AudioRecorder

Status: Completed

Implementation:

- Obtain the `SpeechEndDetector` instance before stopping the recording.
- Stop microphone recording and finalize the original WAV writer.
- Complete and await queued VAD processing before reading speech boundaries.
- Obtain the final `SpeechStart` and `SpeechEnd` values.
- Generate a unique output path for the trimmed WAV file.
- Invoke `FinalizeRecordingFile()` after VAD processing has completed.
- Return the trimmed WAV file when trimming succeeds.
- Return the original recording when no speech boundaries are available.
- Delete the original recording on a best-effort basis when finalization fails and the original file will not be returned.
- Delete the finalized file if cancellation is detected after finalization.
- Propagate finalization errors to the caller.

Current implementation behavior:

1. `StopRecordingAsync()` captures the current `SpeechEndDetector` reference.
2. Recording is stopped and the recording-stopped event is awaited.
3. `StopRecordingAsync()` delegates finalization to `FinalizeRecordingAfterProcessingAsync()`.
4. `FinalizeRecordingAfterProcessingAsync()` waits for the VAD processing task.
5. Recording and VAD processing errors are checked.
6. Cancellation is checked before finalization.
7. A unique trimmed-output path is generated.
8. `FinalizeRecordingFile()` is invoked with the detected speech boundaries.
9. The finalized file path is returned unless cancellation is detected after finalization.
10. The caller (`VoiceInputService`) remains responsible for deleting the returned file after transcription.

Verification:

Execution date: 2026-12-05

Debug:

- Test suite: 124/124 passed.
- Failed: 0.
- Skipped: 0.
- Application build: succeeded.

Release:

- Test suite: 126/126 passed.
- Failed: 0.
- Skipped: 0.
- Application build: succeeded.

The above results were reported by the developer after executing `testbuildlld`.

Dedicated regression tests added:

- `FinalizeRecordingAfterProcessingAsync_waits_for_processing_before_reading_speech_range`
- `FinalizeRecordingAfterProcessingAsync_returns_original_when_speech_was_not_detected`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_when_processing_fails`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_when_trimming_fails`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_when_cancelled_before_finalization`

Test coverage boundary:

- The tests exercise `FinalizeRecordingAfterProcessingAsync()`, which is called by the production `StopRecordingAsync()` workflow.
- The tests do not instantiate the physical NAudio microphone device or directly execute the complete hardware-dependent `StopRecordingAsync()` path.
- Cancellation before finalization is covered.
- The post-finalization cancellation cleanup branch is present in the implementation but is not directly covered by a dedicated regression test.
- Whisper-side temporary-file ownership and transcription lifecycle verification remain assigned to TASK25-4.

Acceptance criteria:

1. VAD processing completes before speech boundaries are accessed: Verified.
2. A valid speech range produces a trimmed WAV file: Verified.
3. A recording without speech boundaries returns the original WAV file: Verified.
4. Trimming failures do not return a partial or invalid output file: Verified through failure propagation and cleanup behavior.
5. Temporary files are cleaned up according to their ownership: Recording-finalization paths verified; Whisper-side lifecycle remains assigned to TASK25-4.
6. Cancellation after finalization does not leave the returned file intentionally retained: Implementation verified by source inspection; dedicated regression coverage remains a follow-up.
7. The integrated workflow has dedicated regression tests: Verified through the production finalization helper.
8. Debug and Release test suites pass: Verified.
9. Debug and Release application builds succeed: Verified.

TASK25-3 is completed. Remaining lifecycle and cancellation coverage is tracked under TASK25-4.


### TASK25-4 - Verify Whisper Input and Failure Paths

Status: Completed

Objective:

Verify that the finalized recording is passed to Whisper and that temporary-file ownership and cleanup remain correct across success, failure, and cancellation paths.

#### Implementation Changes

Updated:

- `Services/AudioRecorder.cs`
- `Services/VoiceInputService.cs`

The implementation now supports injecting file-deletion actions into the internal processing paths.

This allows tests to observe cleanup ownership and deletion attempts without changing the production cleanup behavior.

Production constructors continue to use best-effort file deletion.

#### Tests Added or Updated

Updated:

- `tests/LocalLlmDesktop.Tests/AudioRecorderTests.cs`
- `tests/LocalLlmDesktop.Tests/VoiceInputServiceTests.cs`

AudioRecorder tests:

- `FinalizeRecordingAfterProcessingAsync_waits_for_processing_before_reading_speech_range`
- `FinalizeRecordingAfterProcessingAsync_returns_original_when_speech_was_not_detected`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_when_processing_fails`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_once_when_trimming_fails`
- `FinalizeRecordingAfterProcessingAsync_deletes_original_when_cancelled_before_finalization`
- `FinalizeRecordingAfterProcessingAsync_deletes_finalized_file_once_when_cancelled_after_finalization`

VoiceInputService tests:

- `RunAsync_does_not_start_next_recording_until_callback_completes`
- `RunAsync_keeps_file_during_callback_and_deletes_it_once_after_callback`
- `RunAsync_deletes_recorded_file_when_whisper_fails`
- `RunAsync_deletes_recorded_file_when_whisper_is_cancelled`
- `RunAsync_does_not_call_whisper_when_recording_fails`
- `RunAsync_deletes_silent_recording_when_transcription_is_empty`
- `RunAsync_does_not_call_whisper_when_audio_trimming_fails`

#### Verified Behavior

1. The finalized recording path is passed to Whisper.
2. The recording file remains available while Whisper processes it.
3. The recording file remains available while the transcription callback executes.
4. The recording file is deleted after successful processing.
5. The recording file is deleted after Whisper failure.
6. The recording file is deleted after cancellation.
7. Recording failure prevents Whisper invocation.
8. Trimming failure prevents Whisper invocation.
9. Empty transcription results do not invoke the callback.
10. The recording file is cleaned up after an empty transcription result.
11. The next recording does not start before the previous callback completes.
12. Cleanup attempts are verified to occur once in the tested failure and cancellation paths.
13. Cancellation after finalization deletes the finalized temporary file once.

#### Verification Results

Execution date: 2026-12-05

The developer reported successful execution of the complete `testbuildlld` workflow.

- Debug test suite: all tests passed.
- Release test suite: all tests passed.
- Debug application build: succeeded.
- Release application build: succeeded.

Exact test counts are not recorded in this entry because they were not included in the verification report associated with this commit.

#### Test Coverage Boundary

The tests exercise hardware-independent recording-finalization and transcription-lifecycle boundaries.

They do not establish the behavior of the complete physical microphone capture workflow.

The following remain assigned to TASK25-5:

- Physical microphone recording.
- Actual VAD behavior with microphone input.
- Actual trimmed WAV output produced during microphone recording.
- Actual Whisper transcription using the resulting recording.
- Runtime recognition-quality comparison.

#### Acceptance Criteria

1. The finalized recording is passed to Whisper: Verified.
2. The file remains available throughout transcription: Verified.
3. The file remains available throughout callback execution: Verified.
4. Cleanup occurs after successful processing: Verified.
5. Cleanup occurs after transcription failure: Verified.
6. Cleanup occurs after cancellation: Verified.
7. Recording failure prevents Whisper invocation: Verified.
8. Trimming failure prevents Whisper invocation: Verified.
9. Empty transcription results are handled correctly: Verified.
10. Cleanup ownership and deletion attempts are verified: Verified.
11. Debug and Release test suites pass: Verified by developer report.
12. Debug and Release application builds succeed: Verified by developer report.

TASK25-4 is completed.

Physical microphone integration and runtime recognition-quality verification remain assigned to TASK25-5.


### TASK25-5 - Runtime Verification

### TASK25-5 - Runtime Verification

Status: Completed

Objective:

Verify the integrated microphone recording, VAD segmentation,
WAV trimming, and Whisper transcription workflow using actual
hardware and the Whisper CUDA runtime.

The purpose was to verify runtime behavior, not to tune VAD
parameters or optimize recognition accuracy.

#### Verification Environment

- OS: Windows
- GPU: NVIDIA GeForce RTX 4070 12GB
- Audio input: ELECOM HS-HP20(BK) USB headset
- STT: Whisper.net 1.9.1
- Model: ggml-tiny.bin
- Runtime: CUDA
- Audio format: PCM, 16 kHz, 16-bit, mono
- Language: Japanese (ja)

The diagnostic program `tools/WhisperRuntimeProbe` was used
to inspect WAV metadata and execute Whisper transcription.

The probe reports:

- File size.
- Audio duration.
- Sample rate.
- Channel count.
- Bit depth.
- Audio encoding.
- Whisper runtime information.
- Transcription output.
- Transcription processing time.

Transcription results are also saved as UTF-8 text files
beside the corresponding WAV files.

#### Runtime Verification Results

##### 1. Short Utterance

Actual speech:

「ウィスパー認識のテスト中です」

Before trimming:

- File size: 144,302 bytes
- Duration: approximately 4.508 seconds
- Transcription: 「リスパーにしきのテスト中です」

After trimming:

- File size: 75,564 bytes
- Duration: approximately 2.360 seconds
- Transcription: 「リスパーに仕事を出す。」

Observed:

- Audio playback confirmed that the spoken portion remained
  after trimming.
- Duration was reduced by approximately 2.148 seconds.
- Whisper transcription did not match the actual utterance.

Assessment:

Recording and trimming worked for this short utterance.
Recognition accuracy must be evaluated separately from
the trimming result.

##### 2. Long Utterance with a Short Pause

The recording contained a long utterance followed by a second
utterance after a short pause.

Observed:

- Both utterances were recorded in the same WAV file.
- The short pause did not terminate recording.
- Both parts were represented in the transcription results.

Before trimming:

- File size: 400,302 bytes
- Duration: approximately 12.508 seconds
- Transcription:
  「音声を録音し、トリミング処理を程康してからテキスト変換するテストを実施しています。現在は長分によるテスト中です。」

After trimming:

- File size: 272,684 bytes
- Duration: approximately 8.520 seconds
- Transcription:
  「音声を録音し、取り名具処理を踊ってから、テキスト変換するテストを実施しています。現在は超分によるテスト中です。」

Observed duration reduction:

Approximately 3.988 seconds.

Assessment:

The recording workflow preserved the short pause between
the two utterances without terminating recording.

Whisper recognized content corresponding to both utterances
after trimming.

The transcription results alone do not prove complete acoustic
preservation. Playback verification remains the stronger
method for confirming the retained audio boundaries.

##### 3. Speech Immediately After Recording Starts

Actual speech:

「録音開始直後から録音開始したらどうなるかというテストをしています」

Speech was started without an intentional waiting period
after recording was initiated.

Before trimming:

- File size: 208,302 bytes
- Duration: approximately 6.508 seconds
- Transcription:
  「僕を解釈直後から6分解釈したらどうなるかというデストをしています」

After trimming:

- File size: 152,684 bytes
- Duration: approximately 4.770 seconds
- Transcription:
  「クオン開始直後から6オン開始したらどこなるかというデストをしています」

Observed duration reduction:

Approximately 1.738 seconds.

Assessment:

A WAV file was generated and Whisper transcription completed
for speech started immediately after recording began.

The transcription contained content corresponding to the
beginning and end of the utterance.

However, transcription output alone does not prove that no
audio samples were lost at the beginning of the recording.

##### 4. Automatic Recording Termination After Speech

Observed:

After the final utterance ended, recording automatically
terminated after a period of silence.

Assessment:

VAD-based silence detection and automatic recording termination
worked under the tested microphone and environment conditions.

This observation does not establish reliability under arbitrary
noise conditions or speech patterns.

#### Whisper Recognition Assessment

Whisper transcription executed successfully for the tested
recordings.

However:

- Recognition errors occurred before trimming.
- Recognition errors also occurred after trimming.
- Transcription results changed between the original and
  trimmed recordings.

The results do not establish that trimming improved or degraded
recognition accuracy.

The following are separate evaluation areas:

1. Whether recording, VAD, and trimming preserve the intended
   speech audio.
2. How accurately Whisper transcribes the retained audio.

Only the first area was the primary objective of this Task.

No comparison of different Whisper model sizes was performed.

#### Implementation Decision

No VAD threshold, silence duration, or trimming padding changes
were justified by the observed results.

The existing 200 ms leading and trailing padding was retained.

No implementation changes were made as a result of this
Runtime Verification.

Recognition accuracy optimization remains outside the scope
of this Task.

#### Verification Boundary

The following were not verified:

- Automatic termination when recording starts with silence
  and speech is never detected.
- VAD behavior under substantial environmental noise.
- Stability during long-duration recording.
- Behavior with different microphones and input levels.
- Quantitative Whisper recognition accuracy.
- Complete sample-level preservation of every recording boundary.

The no-speech termination behavior is tracked separately
in Section 6.

#### Acceptance Criteria

1. Actual microphone recording works: Verified.
2. Short utterances can be recorded and trimmed: Verified.
3. Long utterances can be recorded and trimmed: Verified.
4. Short pauses between utterances do not prematurely terminate
   recording: Verified.
5. Speech immediately after recording startup produces a WAV
   file and transcription: Verified.
6. Speech-end silence detection terminates recording under
   the tested conditions: Verified.
7. Trimmed WAV files can be passed to Whisper CUDA Runtime:
   Verified.
8. Original and trimmed WAV metadata and transcription results
   can be inspected: Verified.
9. Recognition errors are evaluated separately from trimming:
   Verified.
10. No unsupported VAD or padding changes are introduced:
    Verified.

TASK25-5 is completed.

### TASK25-6 - Initial Silence Behavior Evaluation

Status: Pending

Objective:

Evaluate the expected recording behavior when recording starts
but no speech is detected.

This Task begins with requirement clarification, not implementation.

#### Initial Evaluation

Determine:

- Whether automatic termination is required when no speech
  has ever been detected.
- What the expected behavior should be if the user remains silent.
- Whether a timeout is appropriate.
- If a timeout is required, what duration is suitable.
- Whether the initial-silence timeout should be independent
  of the existing post-speech silence duration.

Do not assume that the existing VAD silence duration should
be reused for initial silence.

#### Implementation Decision

Implementation must not begin until the expected behavior
and its requirements have been agreed upon.

Depending on the evaluation result, possible outcomes include:

- Implementing initial-silence automatic termination.
- Retaining the current behavior without automatic termination.
- Adopting another explicitly defined recording lifecycle.

Any implementation must preserve the existing post-speech
silence termination behavior unless a separate requirement
justifies changing it.

#### Verification

After the expected behavior is decided, define appropriate
automated tests and runtime verification.

At minimum, distinguish:

- Recording starts with no speech.
- Speech begins after an initial silent period.
- Speech is detected and subsequently followed by silence.
- Recording is cancelled before speech is detected.

TASK25-6 must not be marked Completed until the agreed
behavior has been implemented, if necessary, and verified.



## 6. Known Separate Behavior: No-Speech Recording

The current `RecordUntilSilenceAsync()` waits for
`_silenceDetected`.

The completion signal is produced when
`SpeechEndDetector.Process()` detects the end of a speech segment.

When speech has never been detected,
`SpeechActivityTracker.Process()` returns `false` for silent frames.

Consequently:

- `SpeechEndDetector.Process()` does not report speech termination.
- `ProcessAudioQueueAsync()` does not complete `_silenceDetected`.
- `RecordUntilSilenceAsync()` continues waiting until cancellation
  or another error occurs.

This behavior is confirmed by source inspection.

However, a physical microphone test with silence-only input
has not been performed.

This behavior must not be confused with the verified case where
speech is detected and recording terminates after subsequent silence.

Status:

- Source-level behavior: Confirmed.
- Silence-only runtime verification: Not performed.
- Required correction: Not yet decided.
- Implementation change: Not performed.

STEP25 completion remains pending until this behavior is
explicitly evaluated and its disposition is recorded.

Do not introduce a timeout or recording workflow redesign
as part of unrelated documentation maintenance.

## 7. Verification Requirements

After each meaningful implementation change, run the relevant targeted tests.

Before completing a Task, run the applicable Debug and Release test suites.

Build the application when production source changes.

Record only results actually observed.

Historical test counts must not be presented as current results.

Runtime verification is required for TASK25-5 and cannot be replaced by unit tests.

## 8. Explicit Exclusions

Unless a demonstrated defect makes them necessary, do not use this Step to:

- Redesign the entire voice architecture.
- Replace the VOICEVOX integration.
- Change the speech synthesis engine.
- Introduce unrelated UI features.
- Modify unrelated Ollama chat functionality.
- Perform unrelated configuration refactoring.
- Add speculative performance optimizations.

## 9. Progress Management

This file is the sole authority for the active Step and task order.

`development_log.md` records completed work, actual test results, defects, technical decisions, and approved plan changes.

It does not independently define task order.

Current progress:

- TASK25-1: Completed.
- TASK25-2: Completed.
- TASK25-3: Completed.
- TASK25-4: Completed.
- TASK25-5: Completed.
- TASK25-6: Pending.

STEP25 status: In Progress.

TASK25-1 through TASK25-5 are complete.
STEP25 completion is pending TASK25-6.

---

The planned implementation, automated regression testing,
and primary runtime verification are complete.

STEP25 completion is pending the disposition of the
no-speech recording termination behavior described in Section 6.

A Task is complete only when its acceptance criteria have
been verified.

Completing all currently listed Tasks does not automatically
complete STEP25 while a separately identified Step-level
behavior remains unresolved.
