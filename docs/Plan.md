
# Plan

## 1. Current Step

**STEP24 - Voice Streaming Stability and Regression Testing**

Status: In Progress

### Objective

Improve the reliability of the voice-output streaming workflow and establish regression tests for normal completion, end-of-stream handling, and resource lifecycle behavior.

The objective is not to redesign the entire voice subsystem.

The priority is to verify and stabilize the existing streaming implementation while preserving its established responsibilities and interfaces.

## 2. Scope

The current Step focuses on:

- WAV streaming behavior.
- WAV chunk parsing.
- End-of-stream handling.
- Normal playback completion.
- Stream and response resource disposal.
- Asynchronous task completion.
- Regression tests for streaming edge cases.

The implementation must remain consistent with the architecture defined in `Architecture.md`.

## 3. Development Principles

### 3.1 Preserve Existing Architecture

Do not introduce unnecessary architectural changes.

Keep the established separation between:

- VOICEVOX synthesis.
- Audio stream representation.
- Audio playback.
- ViewModel workflow coordination.

Changes must preserve existing service contracts unless a concrete defect requires an interface modification.

### 3.2 Prioritize Correctness

Streaming code must correctly handle:

- Normal stream completion.
- EOF detection.
- Partial data.
- WAV chunk boundaries.
- Malformed or incomplete data.
- Cancellation.
- Playback completion.
- Resource disposal.

Do not assume that a stream ending is equivalent to every downstream playback operation having completed.

### 3.3 Test the Observable Behavior

Tests should verify externally observable behavior rather than relying unnecessarily on implementation-specific call counts.

Use deterministic test data and controlled asynchronous completion.

Avoid assertions that depend on incidental scheduling or internal implementation details unless those details are part of the required contract.

### 3.4 Avoid Unnecessary Production Changes

If a test fails, determine whether the cause is:

- Production implementation.
- Test expectation.
- Test synchronization.
- Test data.
- Asynchronous execution ordering.

Do not modify production code merely to make an incorrect test pass.

## 4. Task Sequence

### STEP24-2 - WAV End-of-Stream Handling

Objective:

Verify correct processing when the WAV `data` chunk size is represented by `uint.MaxValue`.

#### STEP24-2-2 - EOF Normal Completion Test

Verify that a WAV stream with a `data` chunk size of `uint.MaxValue` terminates normally when the actual stream reaches EOF.

Test requirements:

- Use deterministic WAV test data.
- Use a small audio payload to keep the test efficient.
- Verify that EOF is detected.
- Verify that the playback operation can complete.
- Verify that asynchronous processing terminates.
- Verify that resources are disposed appropriately.
- Avoid asserting incidental Stop method call counts.

The test should synchronize with actual completion signals rather than assuming that EOF detection and playback completion happen simultaneously.

#### Known Test Correction

The initial test used an incorrect expectation:

`StopCallCount == 1`

This assertion was removed because the call count was not a reliable representation of the required observable behavior.

The revised test approach uses:

- A 320-byte audio payload.
- EOF detection.
- Waiting for `PlayCalled`.
- Explicit player completion.
- Awaiting the playback task.

The test failure was identified as an incorrect test expectation rather than a confirmed production defect.

### STEP24-2 - Acceptance Criteria

The relevant WAV streaming tests must establish:

1. A `uint.MaxValue` data chunk does not prevent normal EOF termination.
2. The playback operation can complete after EOF.
3. The asynchronous task does not remain indefinitely incomplete.
4. The test does not depend on an unjustified internal call count.
5. Existing streaming tests continue to pass.
6. No regression is introduced in normal playback behavior.

## 5. Verification Requirements

Execute the relevant test suite after each meaningful change.

Required verification:

- Debug test execution.
- Release test execution.
- Relevant targeted regression tests.
- Application build when production source changes.

Record actual results.

Do not copy previously observed test counts as current results without executing the tests again.

If the implementation changes, run the appropriate regression tests before considering the task complete.

## 6. Explicit Exclusions

Unless a defect demonstrates that they are necessary, do not use this Step to:

- Redesign the entire voice architecture.
- Replace the VOICEVOX integration.
- Change the speech synthesis engine.
- Introduce unrelated UI features.
- Modify unrelated Ollama chat functionality.
- Perform unrelated configuration refactoring.
- Add speculative performance optimizations.

## 7. Progress Management

The task sequence in this file is authoritative.

`Development_log.md` records the actual implementation and any approved modifications to this plan.

When a Task is completed:

- Verify its acceptance criteria.
- Record the implementation and test results.
- Update this file if the remaining task sequence has changed.

Do not mark STEP24 complete merely because STEP24-2-2 is complete.

The entire Step must satisfy all of its original and approved additional acceptance criteria.

## 8. Next Step Transition

Do not define the next Step based solely on assumptions.

Before starting a new Step:

1. Verify that STEP24 is complete.
2. Record the final results in `Development_log.md`.
3. Identify remaining defects or technical debt.
4. Define the next Step's objective and scope.
5. Establish task order and acceptance criteria.
6. Update this file.

The next Step must be based on the verified implementation state.
