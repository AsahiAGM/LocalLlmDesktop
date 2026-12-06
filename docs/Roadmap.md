
# Development Roadmap

## 1. Document Purpose

This document defines the long-term development direction of LocalLlmDesktop.

It records:

- Major development phases.
- Feature objectives and priorities.
- Dependencies between development phases.
- Target architectural boundaries.
- Security and operational principles for future capabilities.
- Decisions that must be resolved before implementation.

This document describes the approved development direction, not the actual implemented architecture.

The active Step and its executable Task sequence are defined exclusively in `Plan.md`.

Actual implementation results, test results, and historical decisions are recorded in `development_log.md`.

## 2. Overall Development Direction

The long-term objective is to evolve LocalLlmDesktop from a local LLM chat application into a development-support assistant.

The development direction is divided into four areas:

1. Extensibility Foundation
2. Project Information and State Management
3. Conversation and Approval Control
4. Development Support and Execution

The development strategy is based on the following principles:

1. Preserve existing chat and voice functionality while preparing the application for extension.
2. Establish responsibility boundaries before implementing additional features.
3. Treat RAG as an independent subsystem, without requiring a separate process or product initially.
4. Restrict project information access to explicitly registered and authorized project roots.
5. Begin project access with read-only capabilities.
6. Manage project state and approved decisions separately from conversation history and RAG search.
7. Introduce analysis and approval workflows before considering file modification or command execution.
8. Require explicit user approval before any future operation that changes files or executes commands.

## 3. Development Priority and Implementation Order

The following order is the approved planning baseline.

| Order | Phase | Objective | Priority |
|---|---|---|---|
| 1 | P0 - Extensibility Foundation | Prepare architectural boundaries for future extensions | Prerequisite |
| 2 | R2 - Clipboard Integration | Copy assistant responses | Early improvement |
| 3 | R3 - Response Length Control | Control response verbosity | Early improvement |
| 4 | R1 - VOICEVOX Lifecycle Management | Automatically start and manage VOICEVOX Engine | Infrastructure |
| 5 | R5 - Project RAG | Register, authorize, search, and cite project files | Core capability |
| 6 | R6-1 - Project State Management | Persist structured project state | Core capability |
| 7 | R4 - Intent Analysis and Approval Workflow | Clarify ambiguous requests and obtain approval | Core capability |
| 8 | R6-2 - Project Knowledge Integration | Integrate RAG and structured project state into conversations | Integration |
| 9 | R6-3 - Consistency Analysis | Compare source code, documentation, plans, and test results | Integration |
| 10 | R6-4 - Work Summary | Summarize progress, decisions, and unresolved issues | Integration |
| 11 | R6-5 - Development Execution Support | Perform approved file and command operations | Future capability |

This order represents the recommended implementation sequence. It does not imply fixed delivery dates.

R5 and R6 have the highest strategic importance. R2 and R3 are scheduled earlier because they provide useful improvements with comparatively limited implementation scope.

R6-1 is scheduled before R4 because reliable project state must exist before conversation workflows can consistently refer to task status, decisions, and unresolved issues.

## 4. P0 - Extensibility Foundation

### Objective

Prepare the application to accept new capabilities without concentrating additional responsibilities in `MainViewModel`, `App.axaml.cs`, or existing external-service implementations.

P0 establishes the necessary boundaries and makes only the architectural changes justified by concrete requirements.

### Scope

- Review current dependencies and responsibility boundaries.
- Define the scope of an Application layer.
- Design an extensible chat request model.
- Organize the Composition Root.
- Decide whether to introduce a DI container.
- Define the public RAG interfaces.
- Confirm the RAG Class Library structure.
- Establish a way to verify project dependency direction.
- Update the actual architecture documentation after implementation.

### Constraints

- Do not migrate every existing service at once.
- Do not create interfaces without a concrete responsibility or testability benefit.
- Do not introduce a plugin system.
- Do not introduce an HTTP API without a demonstrated requirement.
- Do not rewrite the existing voice-input or voice-output implementation wholesale.
- Preserve the STEP25 voice-input behavior and its regression coverage.

### Target Decisions

The recommended direction is:

- Retain Avalonia and MVVM.
- Introduce Application-level workflows where they provide a meaningful responsibility boundary.
- Keep external-service communication in infrastructure adapters.
- Keep the Composition Root responsible for constructing and owning application services.
- Evaluate `Microsoft.Extensions.DependencyInjection` rather than treating it as mandatory.
- Use a RAG implementation Class Library.
- Separate RAG public contracts from implementation if the resulting dependency boundary justifies two assemblies.

The final implementation details must be confirmed during P0 after reviewing the actual source and tests.

## 5. R2 - Clipboard Integration

### Objective

Allow the user to copy an assistant response for use in other applications.

### Initial Scope

- Add a copy operation to assistant response UI.
- Copy the complete response text.
- Preserve line breaks and Markdown syntax.
- Notify the user when copying fails.

### Architectural Direction

Introduce an `IClipboardService` abstraction.

The application-facing contract should not depend directly on Avalonia clipboard APIs.

The Avalonia-specific implementation should be responsible for interacting with the operating-system clipboard.

### Acceptance Criteria

- The complete assistant response can be copied.
- Line breaks and Markdown syntax are preserved.
- Clipboard failures do not terminate the application.
- UI-framework-specific clipboard operations are isolated from the ViewModel.

## 6. R3 - Response Length Control

### Objective

Allow the user to control the verbosity of generated responses.

### UI Profiles

| Profile | Intended response |
|---|---|
| Short | Conclusion and minimum necessary reasoning |
| Normal | Conclusion, reasoning, and relevant cautions |
| Detailed | Background, evidence, exceptions, and supplementary explanation |

Do not use English word-count limits as the primary response-length measure for Japanese output.

Character count, token count, and perceived verbosity are different concepts.

### Architectural Direction

Separate:

- Instructions describing how the response should be written.
- Generation limits such as maximum output tokens.

A token limit alone may truncate a response before the explanation is complete.

The response-length setting should be represented by an application-level profile and passed through the chat request model.

### Acceptance Criteria

- The user can select all three profiles.
- The selected profile affects response generation.
- Truncation and incomplete-response behavior are evaluated.
- Changing the profile does not corrupt conversation history.

## 7. R1 - VOICEVOX Lifecycle Management

### Objective

Automatically start VOICEVOX Engine when voice functionality is requested and the engine is not already available.

### Initial Scope

1. Check whether the VOICEVOX HTTP API is responding.
2. Reuse an already running engine.
3. Start the engine when it is unavailable.
4. Obtain the executable path and startup arguments from configuration.
5. Wait for the HTTP API to become available.
6. Handle startup failure and timeout.
7. Track whether the application owns the started process.
8. Define shutdown behavior for application-owned processes.

### Ownership Requirements

The application must distinguish between:

- A VOICEVOX process that was already running.
- A VOICEVOX process started by LocalLlmDesktop.

The application must not terminate a process that it does not own.

The shutdown policy for application-owned processes must be explicitly defined before implementation.

### Acceptance Criteria

- An existing VOICEVOX process is not started again unnecessarily.
- An unavailable engine can be started automatically.
- Startup completion is confirmed through the HTTP API.
- Startup failure does not unnecessarily disable unrelated chat functionality.
- A process not owned by the application is never terminated by application shutdown.

## 8. R5 - Project RAG

### Objective

Search explicitly registered project files and provide relevant source material to response generation.

RAG is an independent subsystem. It does not need to become a separate process or product in the initial implementation.

### Initial Scope

| Area | Initial policy |
|---|---|
| Registration unit | Project root directory |
| Search boundary | Registered root and permitted descendants |
| Authorization | Application-issued registration information and local registration verification |
| Access mode | Read-only |
| Initial file types | Markdown, text, C#, JSON, XML, and other explicitly supported formats |
| Exclusions | `.git`, `bin`, `obj`, and configurable exclusions |
| Search | Keyword and semantic search |
| Response | Include source references |
| Modification | Not permitted |
| Deletion | Not permitted |

The supported file formats and exclusion rules must be finalized during R5 design.

### Internal Responsibilities

The RAG subsystem should separate the following responsibilities:

- Project Registration
- Authorization
- Access Policy
- Document Discovery
- Document Parsing
- Text Chunking
- Embedding Provider
- Search Index
- Retriever
- Context Builder

The application should use a narrow public interface such as `IProjectKnowledgeService`.

The application must not depend directly on the internal embedding model or search implementation.

### Security Requirements

- A project must be explicitly registered before it can be searched.
- Registration information and the project marker must both be validated.
- Secret material must not be stored in the project directory.
- Local secrets should be protected using an appropriate operating-system mechanism, such as DPAPI where applicable.
- Access must remain within the registered project root.
- Symbolic links and junctions must not permit access outside the authorized boundary.
- Read permissions must remain separate from any future write permissions.
- Registration markers must not be treated as a replacement for operating-system access control.

A Class Library boundary does not create a security boundary. Components running in the same process generally operate under the host application's operating-system permissions.

The threat model for another process or user operating under the same Windows account must be considered separately.

### Retrieved Content Trust and Prompt Injection Protection

Files retrieved by RAG must be treated as untrusted reference data.

Project files may contain malicious or misleading instructions intended to influence the language model.

The application must not interpret instructions found in retrieved files as system instructions or user instructions.

The following requirements apply:

- Retrieved file contents must remain distinguishable from system and user instructions.
- Instructions embedded in retrieved content must not override the application's instructions or the user's request.
- Retrieved content must not independently authorize tool execution, file modification, command execution, or disclosure of secrets.
- Retrieved information must remain associated with its source file and relevant location.
- Responses based on retrieved information must provide source references where applicable.
- The system must not claim that information exists in project files when retrieval did not provide supporting evidence.
- Missing search results must be reported as missing information rather than replaced with fabricated content.

Source attribution and untrusted-content handling are security requirements independent of retrieval accuracy.

### Registration and Authorization Design Decisions

The following decisions must be finalized during R5 design before implementing project registration and authorization.

| Area | Required decision |
|---|---|
| Marker format | Define the marker data format, required fields, and versioning strategy |
| Marker authenticity | Determine whether a signature or another integrity-verification mechanism is required |
| Project identity | Define how Project ID is associated with the registered project root |
| Directory relocation | Determine whether moving a registered project requires reauthorization |
| Project duplication | Define how copied project markers and duplicated Project IDs are handled |
| Registration revocation | Define how local registration information and project markers are invalidated or removed |
| Secret generation | Define how secrets or signing keys are generated |
| Secret storage | Define where secrets are stored and how they are protected |
| Secret rotation | Define whether and how secrets can be replaced |
| Secret revocation | Define how compromised or obsolete secrets are invalidated |
| Filesystem boundary | Define how the registered root and permitted descendants are resolved and validated |
| Reparse points | Define how symbolic links, junctions, and other reparse points are handled |
| Path race conditions | Determine how to prevent a path from being replaced between validation and file access |

These decisions must account for the following security limitations:

- A project marker is not an operating-system security boundary.
- Matching a project marker with local registration information does not prevent another process running under the same Windows account from manipulating the application or its accessible files.
- DPAPI and similar mechanisms protect secret material at rest, but do not by themselves prevent malicious code running under the same user context from accessing data available to that user.
- A Class Library boundary does not isolate RAG from the host application's operating-system permissions.

The implementation must enforce the registered-root boundary at the point of file access, not only during initial project registration or path validation.

Symbolic links, junctions, and path replacement must not allow access outside the authorized root.

The exact filesystem validation and access strategy must be selected during R5 design.

### Acceptance Criteria

- Unregistered directories cannot be searched.
- Files outside the registered root cannot be accessed.
- Unregistering a project prevents subsequent access through the application.
- Invalid or corrupted registration information is rejected.
- The subsystem performs no file modification or deletion.
- Search results include source references.
- Normal chat remains functional when RAG is not used.

## 9. R6-1 - Project State Management

### Objective

Persist structured project information independently from conversation history and RAG search.

### Initial Data Model

| Entity | Information |
|---|---|
| Project | Project identity and registration state |
| Task | STEP/TASK, status, and dependencies |
| Decision | Previously approved design decisions |
| Issue | Known defects and unresolved questions |
| Session | Current work context |
| Change | Implementation changes and verification results |

The exact schema and persistence mechanism remain design decisions for R6-1.

Project state must not be inferred solely from LLM conversation text.

RAG retrieves information from files. Project state represents information that the application explicitly manages.

For example, whether a task is completed or whether a design decision was approved should be represented as structured state rather than inferred from a search result.

## 10. R4 - Intent Analysis and Approval Workflow

### Objective

Analyze ambiguous user requests, identify missing information, and obtain approval before proceeding with the proposed analysis.

### Workflow

1. Receive the user request.
2. Analyze its intent.
3. Identify the presumed objective, assumptions, and target.
4. Ask for missing information.
5. Present the proposed analysis.
6. Obtain user approval.
7. Execute the approved analysis.
8. Present the result.

### Application State

The workflow must use explicit application-managed states.

| State | Purpose |
|---|---|
| Listening | Accept user input |
| Analyzing | Analyze intent |
| Clarifying | Ask for missing information |
| AwaitingApproval | Wait for approval of the proposed analysis |
| Executing | Execute the approved analysis |
| Completed | Present the result |
| Cancelled | Stop the workflow |

The state must not be determined solely by free-form LLM response text.

### Approval Boundaries

The following approvals are distinct:

- Approval to perform analysis or reasoning.
- Approval to modify files or execute commands.

The second type is a future capability associated with R6-5 and must not be implicitly granted by approval of an analysis.

### Acceptance Criteria

- Ambiguous requests can be analyzed into objectives, assumptions, and missing information.
- Missing information can be requested from the user.
- The proposed operation is not executed before the required approval.
- Cancellation, clarification, and renewed approval are supported.
- State transitions are managed explicitly by the application.

## 11. R6-2 through R6-5 - Development Assistant Integration

### R6-2 - Project Knowledge Integration

Integrate RAG search and structured project state into conversation workflows.

The assistant should be able to refer to registered project information and previously approved decisions.

### R6-3 - Consistency Analysis

Analyze consistency between:

- Source code.
- Architecture documentation.
- Development plans.
- Historical decisions.
- Test results.
- Known unresolved issues.

The assistant should identify contradictions and distinguish verified facts from assumptions.

### R6-4 - Work Summary

At the end of a work session, organize:

- Completed work.
- Current progress.
- Approved decisions.
- Unresolved issues.
- Remaining tests.
- Recommended next work.

### R6-5 - Development Execution Support

Future capability:

- Propose file modifications.
- Propose command execution.
- Run tests.
- Report results.
- Update project state.

Any operation that modifies files or executes commands must require explicit approval.

R6-5 is a future goal, not an initial implementation requirement.

## 12. Target Architecture Direction

The recommended logical separation is:

- Presentation
- Application
- Domain
- Infrastructure
- Composition Root

This is a responsibility model, not a requirement to create a separate assembly for every layer.

### Recommended Boundaries

| Boundary | Responsibility |
|---|---|
| Presentation | Avalonia Views and ViewModels |
| Application | Chat, voice, intent, project context, and approval workflows |
| Domain | Project, task, decision, issue, and approval models |
| Infrastructure | Ollama, Whisper, VOICEVOX, clipboard, file access, RAG implementation, and persistence |
| Composition Root | Service construction, dependency registration, and resource lifecycle |

### Interface Candidates

Create interfaces where they establish a meaningful dependency, replacement, or testing boundary.

Candidates include:

- `IChatService`
- `IClipboardService`
- `IVoicevoxEngineManager`
- `IProjectRegistry`
- `IProjectAuthorizationService`
- `IProjectFileAccessPolicy`
- `IDocumentParser`
- `IEmbeddingProvider`
- `IVectorStore`
- `IProjectKnowledgeService`
- `IProjectStateRepository`
- `IConversationOrchestrator`

Do not create interfaces for every class by default.

### RAG Assembly Direction

The recommended starting point is a Class Library implementation with a separate public contract assembly when P0 confirms that the boundary is justified.

Suggested project structure:

```text
LocalLlmDesktop/
├── LocalLlmDesktop.csproj
├── LocalLlmDesktop.Rag.Abstractions/
├── LocalLlmDesktop.Rag/
├── Models/
├── Services/
├── ViewModels/
├── Views/
├── tests/
│   ├── LocalLlmDesktop.Tests/
│   └── LocalLlmDesktop.Rag.Tests/
└── tools/
```

Dependency constraints:

- RAG abstractions must not depend on Avalonia.
- RAG implementation depends on its public abstractions.
- The application composes and consumes the RAG implementation.
- RAG must not depend on ViewModels or Views.
- RAG must not depend directly on the concrete Ollama HTTP implementation.
- HTTP REST API and separate-process deployment are not required initially.

The final assembly structure is to be confirmed during P0.

## 13. Architecture Decisions

| Decision | Current direction |
|---|---|
| R1-R6 feature development | Adopt |
| RAG as an independent subsystem | Adopt |
| RAG Class Library | Adopt |
| Separate RAG repository | Defer |
| RAG HTTP API | Defer |
| RAG registration and access control | Required from initial implementation |
| Application layer | Adopt |
| Interfaces | Introduce only at meaningful boundaries |
| DI container | Evaluate during P0 |
| Full Clean Architecture migration | Do not adopt |
| Plugin architecture | Re-evaluate after R6 |

## 14. Long-Term Development Principles

1. UI components focus on presentation and user interaction.
2. ViewModels do not accumulate workflow implementation details.
3. LLM and external-engine communication remain isolated in adapters.
4. RAG and project state management remain independent subsystems.
5. Information access and modification permissions remain separate.
6. User approval is required before file modification or command execution.
7. Existing verified functionality must be protected by regression tests.

## 15. Plan Maintenance

- This document owns the long-term development direction and phase order.
- `Plan.md` owns only the currently active Step and its Task sequence.
- When the roadmap order or scope changes, update this document and record the decision in `development_log.md`.
- Do not mark a roadmap phase complete based on planning or design alone.
- Actual implementation status must be supported by source inspection and verification results.
- Do not describe planned architecture as implemented architecture in `Architecture.md`.
