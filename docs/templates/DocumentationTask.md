# Documentation Task Template

Use this template when requesting documentation updates or documentation consistency reviews.

Remove instructions and optional sections that do not apply.
Replace all placeholders with task-specific information.
Do not present unverified implementation details or unapproved proposals as facts.

## 1. Task Information

- **Task ID:** [Identifier]
- **Title:** [Task title]
- **Requesting Role:** [Project Manager / Development / User]
- **Assigned Role:** Document Manager
- **Task Type:** [Documentation Update / Consistency Review / Documentation Restructuring / Other]
- **Related Step / Task:** [Identifier]
- **Status:** [Requested / Approved]

## 2. Objective

[Describe the documentation outcome required.]

## 3. Background and Reason

[Explain why the documentation work is necessary.]

## 4. Target Documents

List the documents that may require inspection or modification.

| Document | Relevant Section | Intended Operation |
|---|---|---|
| [File path] | [Section / Heading] | [Add / Replace / Delete / Review] |

The listed documents are initial targets. Document Manager may identify additional affected documents when required for consistency.

## 5. Information and Evidence

### Confirmed Implementation Facts

- [Fact supported by source code or actual runtime behavior]

### Verification Results

- **Command:** [Actual command executed]
- **Result:** [Actual result]
- **Evidence:** [Test output, report, or other reference]

### Approved Decisions

- [Explicitly approved project or technical decisions]

### Historical Information

- [Relevant prior implementation results or decisions]

### Proposed or Unverified Information

- [Clearly identify proposals, assumptions, or information requiring confirmation]

Do not document proposed or unverified information as implemented facts.

## 6. Required Changes

Describe the intended documentation changes.

### Additions

- [Information to add and its intended location]

### Replacements

- [Existing information to replace and the intended result]

### Deletions

- [Obsolete or duplicated information to remove]

### Review Items

- [References, terminology, section numbering, or consistency issues to inspect]

Do not require changes to documents that are unaffected by the requested outcome.

## 7. Scope and Constraints

### Included

- [Required documentation work]

### Excluded

- [Documents or subjects outside the task]

### Constraints

- Preserve historical records unless an explicit correction or clarification is required.
- Do not describe planned behavior as implemented behavior.
- Do not change project priorities or technical decisions independently.
- Do not modify source code as part of documentation maintenance unless explicitly requested.
- Prepare changes for the user to apply locally; do not write directly to GitHub.

## 8. References

- **Current Repository Branch:** [Branch]
- **Relevant Commit:** [Commit SHA]
- **Implementation Report:** [Reference]
- **Source Code:** [Relevant files]
- **Tests:** [Relevant test files or execution results]
- **Plan:** [Relevant section]
- **Roadmap:** [Relevant section]
- **Architecture:** [Relevant section]
- **Development Log:** [Relevant entry]
- **Other:** [Additional evidence]

Inspect the latest repository version when the task depends on pushed changes.

## 9. Expected Deliverables

Document Manager must report:

1. Documents inspected.
2. Documents requiring changes and the reason.
3. Documents that do not require changes, where relevant.
4. Exact sections to add, replace, or delete.
5. Complete Markdown content for the proposed changes.
6. Evidence supporting the changes.
7. Cross-document consistency review results.
8. References or section numbers requiring correction.
9. Unresolved questions or missing evidence.
10. Whether the documentation task is ready for approval.

## 10. Completion Conditions

The documentation task is ready for approval when:

- [ ] Information is assigned to the correct authoritative documents.
- [ ] Changes are supported by appropriate evidence.
- [ ] Proposed and implemented information are clearly distinguished.
- [ ] Unnecessary duplication is avoided.
- [ ] Relevant references and section headings are consistent.
- [ ] Unresolved issues are explicitly reported.
- [ ] Complete Markdown changes are prepared for local application.

## 11. Additional Instructions

[Task-specific requirements, review priorities, or handoff conditions.]