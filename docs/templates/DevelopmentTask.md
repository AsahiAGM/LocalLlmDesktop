# Development Task Template

Use this template when assigning an implementation, investigation, or verification Task to Development.

Remove instructions and optional sections that do not apply.
Replace all placeholders with task-specific information.
Do not leave unresolved requirements disguised as confirmed decisions.

## 1. Task Information

- **Task ID:** [Step/Task identifier]
- **Title:** [Task title]
- **Requesting Role:** Project Manager
- **Assigned Role:** Development
- **Status:** [Proposed / Approved]
- **Related Step:** [Active Step]

## 2. Objective

[Describe the specific outcome this Task must achieve.]

## 3. Background and Reason

[Explain why this Task is necessary and what problem or requirement it addresses.]

## 4. Scope

### Included

- [Implementation, investigation, or verification item]

### Excluded

- [Explicitly excluded work]
- [Related work that must not be performed as part of this Task]

## 5. References

List the information Development should initially inspect.

- **Plan:** [Relevant section or Task]
- **Architecture:** [Relevant section]
- **Source Code:** [Relevant files, classes, or components]
- **Tests:** [Relevant test files or test areas]
- **Other:** [Roadmap, Development Log, prior decisions, or reports]

These references are starting points, not restrictions on further investigation.

## 6. Approved Decisions and Constraints

### Approved Decisions

- [Explicitly approved technical or behavioral decisions]

### Constraints

- [Existing behavior, interfaces, dependencies, or resource ownership that must be preserved]
- [Framework, compatibility, or performance constraints]

### Unresolved Questions

- [Questions that require investigation or clarification]
- [Do not treat unresolved items as approved requirements]

## 7. Expected Behavior

Describe the observable behavior required after this Task.

- [Expected behavior]
- [Relevant normal behavior]
- [Relevant error, cancellation, or boundary behavior]

For investigation-only Tasks, describe the information and conclusions that must be obtained instead.

## 8. Acceptance Criteria

The Task is accepted when all applicable criteria below are satisfied.

- [ ] [Observable and verifiable criterion]
- [ ] [Observable and verifiable criterion]
- [ ] [Required regression behavior is preserved]
- [ ] [Known limitations and unresolved issues are reported]

## 9. Verification Requirements

Specify the verification required for this Task.

- **Build:** [Required configuration or target]
- **Unit Tests:** [Required test scope]
- **Regression Tests:** [Affected functionality]
- **Integration Tests:** [If applicable]
- **Runtime Verification:** [If applicable]
- **Resource Lifecycle / Cancellation:** [If applicable]

Do not mark a verification item as passed without execution evidence.

## 10. Expected Deliverables

Development must report:

1. Task objective and completion status.
2. Files changed.
3. Implementation or investigation summary.
4. Important technical decisions and reasons.
5. Tests added or modified.
6. Commands executed and actual results.
7. Runtime verification results, when required.
8. Known limitations and unresolved issues.
9. Documentation impact and required handoff.
10. Acceptance criteria that remain unsatisfied, if any.

## 11. Additional Instructions

[Task-specific instructions, dependencies, or handoff conditions.]