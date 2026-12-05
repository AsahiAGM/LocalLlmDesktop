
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
- `AudioRecorder.StopRecordingAsync()` waits for recording finalization and VAD queue processing.
- `AudioRecorder.StopRecordingAsync()` currently returns the original recording file.
- `WaveAudioTrimmer` exists as a standalone utility.
- `WaveAudioTrimmer` is not yet integrated into `AudioRecorder`.
- `VoiceInputService` passes the returned recording file to Whisper.
- `VoiceInputService` attempts to delete the returned temporary file in its `finally` block.

The detected speech boundaries are not yet applied to the WAV file passed to Whisper.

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

Status: In Progress

Design and test the recording-finalization behavior independently of physical microphone hardware where practical.

Cover:

- Speech boundaries are available after the VAD processing queue has completed.
- A recording with detected speech produces a valid speech-range candidate.
- A recording without detected speech has an explicit, documented outcome.
- Trimming failure does not return an invalid file.
- Temporary-file ownership and deletion responsibility are unambiguous.
- The returned file contract for Whisper is explicit.

Avoid adding a new class solely to make a test possible.

First evaluate whether existing classes and interfaces can expose the required behavior cleanly.

### TASK25-3 - Integrate Trimming into AudioRecorder

- Stop microphone recording and finalize the original WAV writer.
- Complete and await queued VAD processing before reading speech boundaries.
- Obtain the final speech start and end values.
- Apply 200 ms leading and trailing padding.
- Return the trimmed WAV file when a valid speech range exists.
- Define the no-speech outcome consistently with TASK25-2.
- Delete the original recording file only after the trimmed output has been created successfully.
- Preserve cancellation and exception behavior.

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
- TASK25-2: In Progress.

A Task is complete only when its acceptance criteria have been verified.

Completing one Task does not complete STEP25.

Do not define the next Step until STEP25 has met its acceptance criteria and its completion has been recorded in `development_log.md`.
