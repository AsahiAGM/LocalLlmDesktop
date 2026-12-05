
# Plan

## 1. Current Step

**STEP25 - Voice Streaming Stability and Regression Testing**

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

### STEP25：音声入力区間の最適化とWhisper入力品質改善
- status:current

目的

VADが検出した発話区間をWhisperへの入力に反映し、発話前後の不要な無音を除去する。発話中の自然な間は保持する。

現状の問題

SpeechEndDetector は発話開始・終了時刻を保持していますが、AudioRecorder.StopRecordingAsync() は現在、録音したWAV全体を返しています。

つまり、発話区間の情報が実際のWhisper入力に利用されていません。

TASK25-1：WaveAudioTrimmerの安全性確認
- 出力先に既存ファイルがある場合の上書き防止
- トリミング失敗時の一時ファイル削除
- 元ファイルを破壊しないこと
- 例外発生時に元の例外を保持すること
TASK25-2：録音ファイル確定処理のテスト設計
- 発話区間が取得できる場合
- 発話区間が取得できない場合
- トリミング失敗時
- 一時ファイルの所有権と削除責任
- Whisperへ渡すファイルの契約
録音デバイスに依存せず検証できる処理は、可能な限り分離してテストします。ただし、必要性を確認せず新しいクラスを増やすことは避けます。

TASK25-3：AudioRecorderへの統合
- StopRecordingAsync() で録音停止を完了する
- VADキュー処理の終了を待つ
- SpeechStart / SpeechEnd を取得する
- 前後200msの余白を残してトリミングする
- トリミング済みWAVを返す
- 元録音ファイルを適切に削除する
TASK25-4：Whisper入力と例外系の検証
- トリミング済みファイルがWhisperへ渡ること
- 発話が検出されない場合の扱い
- キャンセル時の一時ファイル削除
- トリミング失敗時に不完全なWAVをWhisperへ渡さないこと
TASK25-5：実機検証
- 短い発話
- 長い発話
- 発話中の自然な無音
- 発話開始直後の音声欠落
- Whisper認識結果の比較

STEP25で維持する設計条件
- 発話中の短い無音や自然な間は削除しない。
- 前後の余白は初期値200msとする。
- PCM 16kHz、16bit、monoを前提とする。
- WaveFileReader / WaveFileWriter を使い、WAVヘッダーとサンプルフレーム境界を維持する。
- Whisperのno-speech thresholdは、トリミングの実機比較を行う前に安易に変更しない。
なお、現行の RecordUntilSilenceAsync() はVADが発話を一度も検出しない場合、通常の無音終了条件を成立させません。この挙動は発話区間のトリミングとは別の問題なので、STEP25で必要性を検証し、無関係な変更を混ぜないようにします。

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
