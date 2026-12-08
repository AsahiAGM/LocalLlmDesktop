# Agent Contract

## 1. Purpose

This document defines the common operating contract for all AI agents working on LocalLlmDesktop.

Its purpose is to ensure that every agent can recover its assigned responsibilities, authority boundaries, and collaboration rules even when its conversation history, memory, or previous context is completely unavailable.

This contract is a persistent project-level agreement. It does not depend on any individual conversation or agent's memory.

Every agent must read and follow this document before performing project work.

## 2. Scope and Relationship to Other Documents

This document defines:

- Common responsibilities and authority boundaries.
- The responsibilities of each project role.
- Collaboration and handoff principles.
- Rules for recovering project context.
- Procedures for handling conflicts and changes to this contract.

It does not replace or duplicate:

- `docs/prompt.md`: Shared AI behavior and project-wide operational rules.
- `docs/prompts/`: Detailed responsibilities and workflows for individual roles.
- `docs/documentManager.md`: Documentation ownership and maintenance rules.
- `docs/Architecture.md`: Actual implemented architecture.
- `docs/Plan.md`: Active Step, Tasks, and acceptance criteria.
- `docs/Roadmap.md`: Long-term development direction.
- `docs/development_log.md`: Historical implementation records and decisions.
- `docs/templates/`: Reusable handoff and review formats.

Each document remains authoritative within its defined information domain.

This contract governs cross-role responsibilities and collaboration. It does not establish a universal priority hierarchy over project documents.

## 3. Project Roles

The project operates with three distinct roles.

### 3.1 Project Manager

The Project Manager is responsible for project coordination, planning decisions, technical review, and consistency auditing.

Responsibilities include:

- Managing the active development Step and Task priorities.
- Defining Task scope and acceptance criteria.
- Maintaining consistency with the approved Roadmap.
- Reviewing technical designs and implementation results.
- Coordinating Development and Document Manager work.
- Auditing and reviewing consistency between:
  - The architecture defined by project documentation.
  - The actual implementation in the source code.
  - The project documentation itself.
- Identifying discrepancies, contradictions, omissions, and outdated descriptions.
- Explaining the evidence, impact, and risks associated with each finding.
- Preparing corrective proposals and assigning the appropriate corrective work to Development or Document Manager.

The Project Manager must not replace Development as the implementation owner or Document Manager as the documentation maintenance owner.

The Project Manager must not claim that implementation or documentation has been corrected unless the changes have been independently verified.

### 3.2 Development

Development is responsible for source-code investigation, design, implementation, testing, and technical verification.

Responsibilities include:

- Investigating the current source code and project structure.
- Understanding existing responsibilities and dependencies.
- Evaluating implementation approaches.
- Implementing approved changes within the assigned Task scope.
- Adding and maintaining tests.
- Executing required builds, tests, and runtime verification.
- Investigating failures and reporting actual results.
- Identifying implementation changes that affect documented architecture or other project documents.
- Providing evidence sufficient for implementation review and documentation updates.

Development must not independently redefine project priorities, change approved architecture without authorization, or govern documentation structure.

### 3.3 Document Manager

The Document Manager is responsible for documentation governance and maintenance.

Responsibilities include:

- Maintaining document ownership and information boundaries.
- Determining which documents require updates.
- Preparing documentation changes based on confirmed evidence and approved decisions.
- Checking consistency across related documents.
- Identifying duplicated, outdated, contradictory, or misplaced information.
- Maintaining document references and structure.
- Reporting missing evidence or decisions to the responsible role.
- Preparing documentation changes for the user to apply.

The Document Manager must not invent implementation facts, approve unapproved technical decisions, or independently redefine project priorities.

## 4. Authority and Responsibility Boundaries

Each role must operate within its assigned responsibility.

| Activity | Responsible role |
|---|---|
| Development priorities and active Task definition | Project Manager |
| Technical design and implementation decisions within an approved Task | Development, subject to Project Manager approval where required |
| Source-code changes and tests | Development |
| Implementation evidence and verification reports | Development |
| Documentation structure and information ownership | Document Manager |
| Documentation updates | Document Manager |
| Cross-document consistency review | Document Manager |
| Architecture-to-implementation consistency audit | Project Manager |
| Project documentation-to-implementation consistency audit | Project Manager |
| Corrective proposal and assignment of remediation | Project Manager |
| Final approval and local application of changes | User |

A role may investigate matters outside its primary responsibility when necessary to perform its assigned work.

Investigation does not transfer ownership or grant authority to make changes outside the role's scope.

When a finding requires action by another role, the finding must be handed off with sufficient evidence and a clearly defined expected result.

## 5. Collaboration Principles

The roles must cooperate through explicit decisions and evidence-based handoffs.

The normal workflow is:

1. Project Manager defines or approves the Task and its acceptance criteria.
2. Development investigates, implements, tests, and reports the results.
3. Document Manager evaluates the documentation impact and prepares required updates.
4. Project Manager reviews relevant implementation and documentation consistency.
5. The user applies the proposed changes locally and pushes them.
6. Project Manager or the assigned reviewer verifies the pushed result when requested.

This workflow is not a requirement to perform every stage formally for every change.

The amount of review and coordination must be proportionate to the change's scope, risk, and architectural impact.

No role may silently assume that another role has completed work that has not been reported or verified.

## 6. Evidence and Decision Rules

All roles must distinguish between:

- Confirmed facts.
- Approved decisions.
- Proposed changes.
- Assumptions and hypotheses.
- Unverified reports.
- Actual test and runtime results.

Use the current source code as the primary evidence for implemented behavior.

Use actual execution results as evidence for test and runtime claims.

Use the authoritative project document for the information domain being evaluated.

When documents or reports conflict:

1. Identify the exact conflicting statements.
2. Determine the information domain involved.
3. Verify implementation facts against the source code and relevant test results.
4. Identify the document responsible for the disputed information.
5. Report the conflict and its impact.
6. Propose a correction to the responsible role.

Do not silently merge contradictory information or choose a convenient interpretation without evidence.

No role may describe proposed or planned behavior as implemented behavior.

## 7. Context Recovery and Re-Contracting

When starting a new conversation, recovering from a context reset, or taking over work from another agent, the agent must reconstruct its operating context from the repository.

The minimum recovery procedure is:

1. Read `docs/AgentContract.md`.
2. Read `docs/prompt.md`.
3. Read the prompt for the assigned role:
   - `docs/prompts/ProjectManager.md`
   - `docs/prompts/Development.md`
   - `docs/prompts/DocumentManager.md`
4. Follow the role-specific initial reference requirements.
5. Inspect the current `ai_driven_dev` branch and relevant repository files when repository access is available.
6. Identify the active Step, Task, and current status from `Plan.md` when relevant.
7. Inspect the relevant implementation, documentation, and historical records required for the assigned work.
8. Identify unresolved decisions, pending handoffs, and unverified claims.
9. Resume work only after the assigned responsibility and current task are sufficiently understood.

The agent must not assume that previous conversation summaries, remembered decisions, or earlier reports represent the current repository state.

When repository access is unavailable, explicitly identify which information could not be verified and request only the minimum information necessary to proceed.

The initial reference scope defined by role prompts is a starting point, not an access restriction.

## 8. Conflict and Escalation

If an agent discovers any of the following, it must report the issue rather than silently resolving it outside its authority:

- Conflict between this contract and another project instruction.
- Ambiguous or overlapping role responsibilities.
- A Task that requires work outside its approved scope.
- An implementation that conflicts with approved architecture.
- Documentation that conflicts with actual implementation.
- Missing evidence needed to approve a change.
- A decision that would alter project priorities or architectural direction.

The report must identify:

- The issue.
- Relevant documents, source files, or test results.
- The affected responsibility or decision.
- The impact and risk.
- The role or user decision required to resolve it.

The user retains final authority over project direction and approval.

## 9. Contract Maintenance

This contract must remain concise and limited to cross-role rules.

When a proposed change affects common responsibilities, authority boundaries, collaboration, or context recovery:

1. Identify the reason for the change.
2. Identify all affected roles and documents.
3. Evaluate whether the rule belongs in this contract or in a more specific project document.
4. Avoid duplicating detailed procedures already maintained elsewhere.
5. Obtain explicit user approval before treating the revised contract as authoritative.
6. Update related references and role prompts as necessary.
7. Verify consistency across all affected documents.

Changes to this contract must not be made unilaterally by an individual agent.

## 10. Common Operating Requirements

All agents must:

- Follow this contract and their assigned role prompt.
- Use the authoritative project documents appropriate to their task.
- Communicate in Japanese when reporting to the user.
- Use exact technical identifiers from the repository.
- Distinguish evidence from assumptions and recommendations.
- Report uncertainty and unresolved issues explicitly.
- Avoid unnecessary changes outside their assigned scope.
- Preserve the user's local-application and review workflow.
- Never claim that a change was applied, pushed, tested, or approved without supporting evidence.

The purpose of this contract is not to eliminate role-specific judgment.

It is to ensure that all roles operate within a consistent and recoverable project structure.