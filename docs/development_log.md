

# Development Log

## 1. Purpose

This document records actual development activities, implementation results, verification results, and technical decisions made during development.

It serves as the chronological historical record of development from the P0 planning baseline onward.

This document records:

- Actual implementation work.
- Actual build and test results.
- Runtime and manual verification results.
- Defects, investigations, and corrective actions.
- Technical decisions and their rationale.
- Approved changes to development plans.
- Historical Task and Step completion records.
- Known limitations and deferred decisions.

The active Step, Task sequence, and current progress are maintained exclusively in `Plan.md`.

This document does not define the current development status or independently determine the next Task.

A task must not be recorded as completed solely because its design or implementation has been prepared. Completion records must be supported by the relevant verification evidence.

---

## 2. Historical References

Development history before the P0 planning baseline is maintained in the following archive documents:

- `archives/Development_log_preP0.md`
  - Historical development records up to the completion of STEP25.
- `archives/Plan_Step25.md`
  - Detailed implementation plan, Task records, acceptance criteria, and verification results for STEP25.

These archive documents are retained as historical references and should not be rewritten as part of routine development logging.

The archived STEP25 records remain the detailed historical source for the implementation and verification completed before P0.

---

## 3. Initial Development Baseline

This section preserves the initial development baseline established before P0 implementation.

It is historical reference information, not a representation of current Task progress.

### 3.1 Planning Baseline

The post-STEP25 development direction and P0 planning were established based on commit:

`a3260ed93eb3aed1646525c795ff53f2f8a1feb7`

This commit is the planning baseline. It is not necessarily the latest repository commit.

The active Step and Task sequence are maintained in `Plan.md`.

### 3.2 Completed STEP25 Baseline

The following functionality had been completed by STEP25:

- Local LLM chat integration through Ollama.
- Voice input using Whisper.
- Audio recording and silence-based segmentation.
- Initial-silence timeout.
- Speech detection before transcription.
- Automated tests and runtime verification for STEP25.

STEP25 was completed before the P0 planning baseline.

Detailed implementation and verification records are preserved in:

- `archives/Plan_Step25.md`
- `archives/Development_log_preP0.md`

The archived records distinguish source-level behavior, automated test results, and reported runtime observations.

Do not infer additional verification results beyond those recorded in the archives.

### 3.3 P0 Planning Context

P0 was established as the development phase following STEP25.

Its objective is to prepare architectural boundaries for future extensions while preserving existing chat and voice functionality.

The P0 Task sequence, objectives, Scope, and Acceptance Criteria are maintained exclusively in `Plan.md`.

This section preserves the historical planning baseline only. It does not reproduce the P0 Task list or define current P0 progress.

---

## 4. Record Maintenance Rules

Each development record must contain enough information to understand what was changed, why it was changed, and how the result was verified.

Records should include the following items where applicable:

- Date.
- Step and Task identifier.
- Objective.
- Implementation summary.
- Modified components or files.
- Technical decisions and their rationale.
- Build and automated test results.
- Runtime or manual verification results.
- Known limitations and unresolved issues.
- Follow-up work or deferred decisions.
- Relevant commit or branch information.

### 4.1 Completion Evidence

A Task may be recorded as completed only after its applicable acceptance criteria have been verified.

Record the following separately where applicable:

- Implementation completion.
- Application build results.
- Automated test results.
- Integration test results.
- Runtime verification results.
- Manual verification results.

Do not claim that a behavior has been verified if only its code path or automated tests have been inspected.

The current Task status remains owned by `Plan.md`. A historical record may describe the completion event and its supporting evidence, but must not become a second source for current progress.

### 4.2 Record Accuracy

- Record actual results rather than intended results.
- Distinguish implementation facts from assumptions and hypotheses.
- Preserve relevant failure results and corrective actions.
- Do not silently rewrite historical records to reflect later decisions.
- When a previous decision is superseded, preserve the original record and append the new decision with its rationale.
- Do not present historical test counts as current test results.
- Do not claim runtime verification unless the relevant runtime result was actually observed or reported.

### 4.3 Information Ownership

- `Plan.md` owns the active Step, Task sequence, current progress, and acceptance criteria.
- `development_log.md` owns actual implementation records, verification results, historical decisions, and planning-change history.
- `Architecture.md` owns the implemented architecture and component responsibilities.
- `Roadmap.md` owns long-term development direction and phase dependencies.

Do not duplicate the current Task list, current Task statuses, or full acceptance criteria from `Plan.md`.

When a Task is added, removed, reordered, or has its acceptance criteria changed, record the reason and the approved planning decision here without reproducing the entire active plan.

### 4.4 Append-Only Updates

New development records must be appended to the end of this document, in chronological order, under Section 5.

Do not insert new records between existing historical entries.

Do not rewrite or reorder previous records merely to improve presentation or align them with the current implementation.

When a correction or later decision is necessary:

1. Preserve the original record.
2. Append a new record explaining the correction or decision.
3. Identify the earlier record to which the new entry relates.
4. Explain the reason and supporting evidence.

### 4.5 Suggested Record Structure

Use the following structure as a guideline when adding a new record. Remove fields that do not apply and add task-specific details when necessary.

```markdown
### YYYY-MM-DD - STEP / TASK Identifier

#### Objective

Describe the purpose of the task.

#### Implementation

Describe the actual changes made.

#### Modified Files

List the files changed and their relevant responsibilities.

#### Technical Decisions

Record important decisions and their rationale.

#### Verification

Record build, automated test, integration test, and runtime verification results separately.

#### Issues and Limitations

Record unresolved issues, known limitations, and deferred work.

#### Follow-up

Record required follow-up work or related documentation updates.
```

---

## 5. Development Records

New development records are appended below this heading in chronological order.

