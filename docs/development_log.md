# Development Log

## 1. Purpose

This document records actual development activities, implementation progress, verification results, and technical decisions made during development.

It serves as the chronological record of development from P0 onward.

This document must distinguish between:
- Planned work
- Work currently in progress
- Completed implementation
- Verified behavior
- Known limitations
- Deferred decisions

A task must not be recorded as completed solely because its design or implementation has been prepared. Completion requires the relevant verification described in the corresponding Plan.

## 2. Historical Records

Development history before P0 is maintained in the following archive documents:

- `archives/Development_log_preP0.md`
  - Historical development records up to the completion of STEP25.
- `archives/Plan_Step25.md`
  - Detailed implementation plan, task records, acceptance criteria, and verification results for STEP25.

These archive documents are retained as historical references and should not be rewritten as part of routine development logging.

## 3. Development Baseline

### 3.1 Current Status

- STEP25: Completed
- P0: Planned; implementation not yet started
- Current development phase: Extensibility Foundation

### 3.2 Planning Baseline

The post-STEP25 development roadmap and P0 planning were established based on commit:

`a3260ed93eb3aed1646525c795ff53f2f8a1feb7`

This is the planning baseline, not necessarily the latest repository commit.

### 3.3 Completed Baseline Features

The following functionality was completed by STEP25:

- Local LLM chat integration through Ollama
- Voice input using Whisper
- Audio recording and silence-based segmentation
- Initial silence timeout
- Speech detection before transcription
- Automated tests and runtime verification for STEP25

Refer to the archived STEP25 records for detailed implementation and verification information.

## 4. Development Record Maintenance Rules

Each development record must contain enough information to understand what was changed, why it was changed, and how the result was verified.

Records should include the following items where applicable:

- Step and Task identifier
- Objective
- Implementation summary
- Modified components or files
- Technical decisions and their rationale
- Build and automated test results
- Runtime or manual verification results
- Known limitations and unresolved issues
- Follow-up tasks or deferred decisions

### 4.1 Completion Criteria

A task may be recorded as completed only after its applicable acceptance criteria have been verified.

Implementation completion, build success, automated test success, and runtime verification must be recorded separately.

Do not claim that a behavior has been verified if only its code path or automated tests have been inspected.

### 4.2 Record Accuracy

- Record actual results rather than intended results.
- Distinguish implementation facts from assumptions and hypotheses.
- Preserve relevant failure results and corrective actions.
- Do not silently rewrite historical records to reflect later decisions.
- When a previous decision is superseded, record the new decision and its rationale.

### 4.3 Updating the Log

Add new development records in chronological order.

Do not duplicate the full contents of Plan.md or Architecture.md. Record implementation outcomes and decisions here, then update the relevant planning or architecture document separately when necessary.

## 5. Development Records

### 5.1 P0 - Extensibility Foundation

Status: Planned

P0 is intended to establish the architectural foundation for future extensions.

The planned tasks are maintained in `Plan.md`.

No P0 implementation work has been recorded yet.

#### Initial Task

- P0-1: Current Dependency and Responsibility Review

The results of P0-1 will be recorded here after implementation and verification.

---

## 6. Future Records

Append subsequent development records below this section, in chronological order.

Use the following structure as a guideline:

### YYYY-MM-DD - STEP / TASK Identifier

**Status:** Completed / In Progress / Blocked

#### Objective

Describe the purpose of the task.

#### Implementation

Describe the actual changes made.

#### Technical Decisions

Record important decisions and their rationale.

#### Verification

Record build, automated test, and runtime verification results separately.

#### Issues and Limitations

Record unresolved issues, known limitations, and deferred work.

#### Follow-up

Describe the next task or required documentation updates.