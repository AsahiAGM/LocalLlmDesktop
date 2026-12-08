

# Plan

## 1. Current Step Overview

**Current Step:** P0 - Extensibility Foundation

**Status:** Planned

**Current Task:** P0-1 - Current Dependency and Responsibility Review

**Next Task:** P0-2 - Application Layer Boundary Design

P0 is the active development Step. Implementation has not yet started.

### Objective

Prepare the application architecture for future extensions without concentrating additional responsibilities in `MainViewModel`, `App.axaml.cs`, or existing service implementations.

Establish clear responsibility and dependency boundaries before implementing R2, R3, R1, R5, R6, and R4.

P0 must preserve existing chat and voice functionality.

The long-term development order is defined in `Roadmap.md`.

---

## 2. Task Progress

This section is the single authoritative location for the current status of P0 Tasks.

| Task ID | Task | Status |
|---|---|---|
| P0-1 | Current Dependency and Responsibility Review | Planned |
| P0-2 | Application Layer Boundary Design | Planned |
| P0-3 | Chat Request Model Design | Planned |
| P0-4 | Composition Root Organization | Planned |
| P0-5 | DI Container Evaluation | Planned |
| P0-6 | RAG Public Contract Design | Planned |
| P0-7 | RAG Class Library Structure Decision | Planned |
| P0-8 | Dependency Direction Verification | Planned |
| P0-9 | Architecture Documentation Update | Planned |

When Task order or status changes, update this section and the corresponding Current Step Overview fields.

Task objectives, Scope, and Acceptance Criteria are maintained in Section 4.

---

## 3. Step Definition

### 3.1 Scope

- Review current dependencies and responsibility boundaries.
- Define the scope of the Application layer.
- Design an extensible chat request model.
- Organize the Composition Root.
- Evaluate the introduction of a DI container.
- Define the public RAG interfaces.
- Confirm the RAG Class Library structure.
- Establish a way to verify project dependency direction.
- Update architecture documentation after actual implementation changes.

### 3.2 Development Principles

#### 3.2.1 Preserve Existing Functionality

- Preserve existing chat behavior.
- Preserve VOICEVOX synthesis and audio playback.
- Preserve Whisper-based voice input.
- Preserve STEP25 recording segmentation and no-speech behavior.
- Do not perform a wholesale rewrite of existing voice services.
- Run relevant regression tests after changes affecting existing workflows.

#### 3.2.2 Establish Responsibility Boundaries

The target logical responsibilities are:

- Presentation: Views and ViewModels.
- Application: User-facing workflows and orchestration.
- Domain: Application and project state models.
- Infrastructure: External services, file access, and persistence.
- Composition Root: Construction, dependency registration, and resource ownership.

This is a logical responsibility model. It does not require every layer to become a separate assembly.

#### 3.2.3 Introduce Abstractions Only When Justified

Introduce an interface when it provides a concrete benefit in one or more of these areas:

- Dependency direction.
- Testability.
- Implementation replacement.
- Resource ownership.
- Responsibility isolation.

Do not create interfaces for every class.

#### 3.2.4 Preserve Resource Ownership

When organizing the Composition Root or introducing DI:

- Preserve existing `HttpClient` ownership.
- Preserve Whisper runtime and model resource ownership.
- Preserve audio stream disposal behavior.
- Avoid creating duplicate long-lived service instances.
- Define the lifecycle of any new process manager or workflow service.

#### 3.2.5 Avoid Premature Infrastructure

Do not introduce the following without a demonstrated requirement:

- HTTP REST APIs for internal application communication.
- Separate processes for RAG.
- Plugin loading infrastructure.
- Full Clean Architecture migration.
- Broad migration of every existing service.
- Unnecessary third-party dependencies.

---

## 4. Task Definitions

### P0-1 - Current Dependency and Responsibility Review

#### Scope

- Inspect the current project structure.
- Identify the Composition Root.
- Trace ViewModel dependencies.
- Identify existing service interfaces and implementations.
- Identify resource ownership and disposal responsibilities.
- Identify responsibilities currently concentrated in `MainViewModel`.
- Identify dependencies that would obstruct RAG or project-state integration.

#### Acceptance Criteria

1. Current dependency relationships are documented.
2. Existing service and resource ownership is understood.
3. Responsibility overlaps and architectural constraints are identified.
4. Existing behavior is not changed as part of the review.

### P0-2 - Application Layer Boundary Design

#### Scope

- Define which workflows belong in the Application layer.
- Determine which responsibilities should remain in ViewModels.
- Define the boundary between application workflows and infrastructure adapters.
- Determine whether Domain models are required immediately or can be introduced incrementally.

#### Acceptance Criteria

1. Application responsibilities are defined.
2. ViewModel responsibilities are explicitly limited.
3. Infrastructure dependencies are accessed through appropriate contracts.
4. The design does not require a wholesale migration of existing services.

### P0-3 - Chat Request Model Design

#### Scope

- Review the current `IChatService` contract.
- Design a request model that can represent conversation messages and generation settings.
- Consider system instructions and RAG context.
- Keep response-length instructions separate from generation token limits.
- Preserve a path for future streaming support without implementing streaming in P0.

#### Acceptance Criteria

1. The proposed request model supports current chat behavior.
2. Future generation settings can be added without repeatedly expanding positional method parameters.
3. RAG context can be represented without coupling the chat service to RAG internals.
4. Existing conversation history semantics are preserved.
5. The design does not prematurely implement R3 or R5.

### P0-4 - Composition Root Organization

#### Objective

Establish a clear and maintainable Composition Root without requiring a broad migration of existing services or a specific DI container.

#### Scope

- Review service construction in `App.axaml.cs` based on P0-1 findings.
- Define the responsibilities of the Composition Root.
- Define how application workflows and infrastructure implementations are assembled.
- Define resource ownership, initialization, and shutdown responsibilities.
- Identify construction logic that should be extracted from `App.axaml.cs`.
- Determine the minimum source-code changes required to establish the intended structure.
- Keep the design independent of whether P0-5 adopts a DI container.

#### Design and Implementation Boundary

P0-4 consists of both design and implementation.

The design must first establish:

1. Which responsibilities belong to the Composition Root.
2. Which initialization and construction responsibilities should remain in `App.axaml.cs`.
3. Which responsibilities should be extracted into separate classes or methods.
4. How service lifetimes, resource ownership, and shutdown are handled.

Implementation must be limited to the Composition Root changes justified by the P0-1 findings and the approved design.

The following are not required by default:

- Migrating every existing service.
- Rewriting existing service implementations.
- Introducing a DI container.
- Moving unrelated application logic.
- Creating abstractions without a concrete architectural benefit.

Any broader migration must be justified by a concrete requirement and explicitly approved before implementation.

#### Acceptance Criteria

1. Composition Root responsibilities are explicitly documented.
2. The responsibilities of `App.axaml.cs` are clear.
3. Any required extraction of construction or initialization logic is implemented.
4. Service construction responsibilities are explicit.
5. Application lifecycle and resource ownership remain deterministic.
6. Existing services are not instantiated more than once unintentionally.
7. Existing application startup and shutdown behavior remains valid.
8. The design remains valid whether P0-5 adopts or defers a DI container.
9. No unrelated service migration is included.

### P0-5 - DI Container Evaluation

#### Scope

- Evaluate `Microsoft.Extensions.DependencyInjection`.
- Compare container-based registration with the current manual construction approach.
- Consider Singleton, Transient, and application-managed workflow lifetimes.
- Determine how conversation- or project-specific state should be scoped in a desktop application.

#### Acceptance Criteria

1. A documented decision is made to adopt or defer a DI container.
2. The decision is supported by concrete construction and lifecycle requirements.
3. If adopted, service lifetimes and disposal ownership are defined.
4. DI adoption does not become an unrelated migration of all application services.

### P0-6 - RAG Public Contract Design

#### Scope

- Define the application-facing RAG API.
- Define project identity and search request/result models.
- Include source path and location information in search results.
- Keep embedding and indexing implementation details behind the public contract.
- Ensure the contracts do not depend on Avalonia.

#### Candidate Public Interface

`IProjectKnowledgeService`

#### Candidate Search Result Information

- Retrieved text.
- Project-relative source path.
- Relevant location within the source.
- Search score.
- Document identity or index update information.

#### Acceptance Criteria

1. The RAG public API is defined.
2. Public contracts do not depend on UI types.
3. Search results can identify their source.
4. The application does not depend on a concrete embedding or vector-store implementation.
5. The contract is sufficient for a later HTTP adapter if one becomes necessary, without requiring HTTP now.

### P0-7 - RAG Class Library Structure Decision

#### Scope

- Evaluate a separate RAG implementation Class Library.
- Evaluate a separate abstractions assembly.
- Determine whether public contracts and implementation should be separated.
- Define project references and dependency direction.
- Define the test project structure.
- Keep all projects in the existing repository and solution initially.

#### Target Dependency Direction

If separate abstractions and implementation assemblies are justified, the intended dependency direction is:

```text
LocalLlmDesktop
      |
      +----------> Rag.Abstractions
      |
      +----------> Rag
                      |
                      +----------> Rag.Abstractions
```

The application may reference both the public contracts and the concrete implementation assembly.

The Composition Root is responsible for constructing the implementation and exposing it through the application-facing contract.

The RAG implementation must not depend on:

- Views
- ViewModels
- Avalonia UI
- Application presentation logic

The RAG implementation must depend on abstractions rather than the concrete Ollama HTTP implementation.

This dependency structure is a design target, not a requirement to create two assemblies. If a separate abstractions assembly does not provide sufficient architectural value, a single RAG Class Library may be preferable.

#### Acceptance Criteria

1. The RAG assembly structure is decided.
2. The reason for separating or combining contracts and implementation is documented.
3. Project references and dependency direction are explicitly defined.
4. The Composition Root can construct the RAG implementation through the public contract.
5. RAG does not depend on Views or ViewModels.
6. RAG does not depend directly on the concrete Ollama HTTP implementation.
7. Separate repository, NuGet distribution, and HTTP hosting are not introduced without a demonstrated requirement.

### P0-8 - Dependency Direction Verification

#### Scope

- Determine how project dependency direction can be checked.
- Evaluate compile-time project references and automated architecture tests.
- Prevent infrastructure implementation details from leaking into application-facing contracts.

#### Acceptance Criteria

1. Important dependency constraints are explicitly identified.
2. A practical verification method is selected.
3. The verification method can run in the existing development and test workflow.
4. No unnecessary architecture-testing dependency is introduced.

### P0-9 - Architecture Documentation Update

#### Scope

- Update `Architecture.md` to match the actual architecture after P0 implementation.
- Record only implemented components, dependencies, and responsibilities.
- Keep future development direction in `Roadmap.md`.
- Keep task order in this file.

#### Acceptance Criteria

1. `Architecture.md` matches the resulting source code.
2. Planned but unimplemented components are not described as existing.
3. `Roadmap.md`, `Plan.md`, and `Architecture.md` have distinct responsibilities.
4. Documentation changes are consistent with the implementation.

---

## 5. Verification Requirements

After each meaningful implementation change:

1. Run the relevant targeted tests.
2. Build the application when production source changes.
3. Run Debug and Release test suites before completing P0 when applicable.
4. Verify existing chat and voice behavior after changes to shared workflows or service construction.
5. Inspect resource disposal and cancellation behavior when lifecycle code changes.

Documentation-only tasks do not require application tests, but their statements must be checked against the source and the other project documents.

Record only results that were actually observed.

---

## 6. Step Acceptance Criteria

P0 is considered complete only when all of the following conditions are satisfied.

### Architectural Decisions

1. The Application layer responsibility boundary is documented.
2. The Chat Request Model design is documented and preserves current chat behavior.
3. The Composition Root structure and resource ownership are explicitly defined.
4. The DI container adoption decision is documented with its technical rationale.
5. The RAG public contract is defined independently from its implementation.
6. The RAG Class Library and assembly dependency structure are decided.
7. The dependency direction verification method is selected.

### Implementation and Documentation

8. Any source-code changes required by the approved P0 decisions are implemented.
9. `Architecture.md` reflects the actual resulting implementation.
10. `Roadmap.md`, `Plan.md`, and `Architecture.md` have distinct and consistent responsibilities.
11. No planned but unimplemented component is described as an existing implementation.

### Regression and Verification

12. The application builds successfully in the applicable configurations.
13. Debug and Release test suites pass.
14. Existing chat behavior remains functional.
15. Existing voice input and voice output behavior remains functional.
16. Resource ownership, disposal, and cancellation behavior remain valid after architectural changes.

### Scope Control

17. No unrelated feature implementation is included.
18. No full migration of existing services is performed without a demonstrated requirement.
19. Any deferred architectural decision is documented with its reason and the condition under which it should be reconsidered.

P0 must not be marked complete solely because all design documents have been written.

The resulting implementation, required verification, and documentation must agree.

---

## 7. Explicit Exclusions

P0 does not implement:

- Clipboard integration.
- Response-length UI or generation profiles.
- VOICEVOX automatic process startup.
- Project registration or RAG indexing.
- Project state persistence.
- Intent analysis or approval workflows.
- File modification or command execution.
- Plugin infrastructure.
- HTTP APIs for internal subsystems.

These features are planned in `Roadmap.md`.

