# Review Task Template

Use this template when requesting a technical design review or implementation review.

Remove instructions and optional sections that do not apply.
Replace all placeholders with review-specific information.
A review request does not imply that the reviewed work is approved.

## 1. Review Information

- **Review ID:** [Identifier]
- **Title:** [Review title]
- **Requesting Role:** [Project Manager / Development / Document Manager]
- **Assigned Role:** [Reviewing role]
- **Review Type:** [Design Review / Implementation Review / Other]
- **Related Step / Task:** [Identifier]
- **Status:** [Requested / In Progress]

## 2. Review Objective

[Describe what needs to be evaluated and why the review is required.]

## 3. Review Target

### Target Reference

- **Repository:** [Repository]
- **Branch:** [Branch]
- **Commit:** [Commit SHA]
- **Pull Request:** [URL, if applicable]

For a design review, identify the proposal or document version instead of a commit when appropriate.

### Target Files and Components

- [File path, class, method, interface, or document section]

### Review Scope

- [Specific changes or behaviors to inspect]

### Excluded Scope

- [Areas explicitly outside this review]

## 4. Requirements and Approved Decisions

### Original Requirements

- [Relevant requirement or Task acceptance criterion]

### Approved Design Decisions

- [Decisions the implementation or proposal must follow]

### Constraints

- [Compatibility, dependency, architecture, resource ownership, or other constraints]

### Unresolved Questions

- [Known uncertainties that the review should evaluate or identify]

## 5. Required References and Evidence

- **Plan:** [Relevant Task and acceptance criteria]
- **Architecture:** [Relevant architectural responsibilities and boundaries]
- **Source Code:** [Relevant files and dependencies]
- **Tests:** [Relevant test files and actual results]
- **Development Report:** [Implementation or investigation report]
- **Other:** [Relevant decisions or documentation]

Inspect additional files and dependencies when necessary to evaluate correctness.

Do not treat an implementation summary as a substitute for source inspection when source-level verification is required.

## 6. Review Criteria

Evaluate the target against the applicable criteria.

- [ ] Requirements and acceptance criteria are satisfied.
- [ ] Implementation or design matches approved decisions.
- [ ] Existing interfaces and architectural boundaries are respected.
- [ ] Error handling and boundary conditions are appropriate.
- [ ] Cancellation, concurrency, and asynchronous behavior are safe where applicable.
- [ ] Resource ownership and lifecycle are correct where applicable.
- [ ] Tests adequately cover the changed behavior.
- [ ] Existing functionality and regression risks are considered.
- [ ] No unrelated or unintended changes are present.
- [ ] Remaining limitations and unresolved issues are identified.

Add review-specific criteria when necessary.

## 7. Required Review Output

Report findings using the following severity levels:

- **Blocking:** Prevents acceptance or introduces a correctness or security risk.
- **Important:** Significant defect, missing requirement, or regression risk.
- **Minor:** Limited issue that does not invalidate the overall result.
- **Observation:** Non-blocking consideration or possible future improvement.

For each finding, provide:

1. Severity.
2. Exact file path and relevant code location or document section.
3. Evidence supporting the finding.
4. Technical explanation and impact.
5. Required correction or recommended action.

Also report:

- Items reviewed.
- Verification evidence inspected.
- Criteria satisfied.
- Criteria not satisfied or not verifiable.
- Remaining risks and unresolved questions.

## 8. Review Conclusion

Select one conclusion:

- **Approved:** No blocking or important findings remain within the review scope.
- **Conditionally Approved:** No blocking finding remains, but specified follow-up work is required.
- **Changes Required:** One or more blocking or important findings prevent approval.
- **Unable to Determine:** Available evidence is insufficient for a reliable conclusion.

Explain the conclusion and list any required follow-up.

## 9. Additional Instructions

[Review-specific priorities, constraints, or questions.]