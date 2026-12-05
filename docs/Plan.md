
# Plan

## 1. Current Step

**STEP25 - Voice Input Segmentation and Whisper Input Optimization**

Status: In Progress

### Objective

Apply VAD-detected speech boundaries to the WAV file passed to Whisper.

Remove unnecessary silence before and after speech while preserving natural pauses within a speech segment.

Improve Whisper input quality without redesigning the existing voice-input architecture.



## 2. Current Implementation State

The following points have been confirmed from the current source code:

- `AudioRecorder` records microphone input as a temporary WAV file.
- The recording format is PCM, 16 kHz, 16-bit, mono.
- Captured PCM data is queued for asynchronous VAD processing.
- `SpeechEndDetector` tracks the earliest detected speech start and latest detected speech end.
- `AudioRecorder.StopRecordingAsync()` waits for recording shutdown and VAD queue processing.
- `AudioRecorder.StopRecordingAsync()` obtains the speech boundaries after VAD processing has completed.
- `AudioRecorder.StopRecordingAsync()` invokes `FinalizeRecordingFile()` to finalize the recording.
- When both speech boundaries are available, the recording is trimmed with 200 ms leading and trailing padding.
- When no speech boundaries are available, the original recording is returned.
- When trimming fails, the original recording is deleted on a best-effort basis by the caller-side failure handling, and the exception is propagated.
- When cancellation is detected after finalization, the returned temporary file is deleted on a best-effort basis.
- `VoiceInputService` passes the returned recording file to Whisper.
- `VoiceInputService` attempts to delete the returned temporary file in its `finally` block.

The speech-range trimming helper is now integrated into `AudioRecorder.StopRecordingAsync()`.

TASK25-3 implementation is present, but dedicated regression tests for the integrated recording workflow have not yet been added or verified.

These statements describe the inspected implementation, not the intended final behavior.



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

- Verify that Whisper receives the trimmed WAV file.
- Verify no-speech handling.
- Verify cancellation cleanup.
- Verify trimming failures do not pass partial files to Whisper.
- Verify that temporary files are deleted by their designated owner.
- Prevent double deletion and premature deletion.

### TASK25-5 - Runtime Verification

Compare recognition behavior using representative recordings:

- Short utterances.
- Long utterances.
- Natural pauses within an utterance.
- Speech beginning close to recording start.
- Whisper recognition results before and after trimming.

Record actual observations.

Do not infer recognition improvements from file-size reduction alone.

## 6. Known Separate Behavior to Evaluate

The current `RecordUntilSilenceAsync()` waits for `_silenceDetected`, which is completed when the VAD-based speech-end condition is detected.

If VAD never detects speech, the normal silence-completion signal may never be produced.

This is distinct from trimming a detected speech range.

Evaluate whether this behavior needs correction within STEP25, but do not silently mix an unrelated recording-timeout redesign into TASK25-1.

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

A Task is complete only when its acceptance criteria have been verified.

Completing one Task does not complete STEP25.

Do not define the next Step until STEP25 has met its acceptance criteria and its completion has been recorded in `development_log.md`.
