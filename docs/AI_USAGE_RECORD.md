# AI Prompt and Use Record

The AI assistant was GitHub Copilot (Claude Sonnet 5.5) working in an interactive session with the candidate. No credentials, secrets or personal data were included in any prompt. Prompts below are lightly condensed; the learner names in tests and the demo are invented.

**Candid summary:** the AI drafted the requirements analysis, the implementation plan, all source code, all tests and these documents. The candidate supplied the assessment, chose the technology and style (C# / .NET 10, SOLID, simple architecture, async, AAA tests) and approved the plan. The candidate's own review notes belong in section 4, which the AI cannot truthfully fill in.

## 1. Interactions

### 1.1 Requirements analysis

- **Prompt:** "Analyse the assessment document and identify functional requirements, business rules and assumptions, edge cases, technical constraints, acceptance criteria and deliverables, and ambiguities. Do not write code or suggest an implementation. Separate what the document says from your own observations."
- **Response summary:** Structured breakdown of F1-F7, rules, edge cases, constraints and 12 open questions. It flagged that the starter project and rubric file were missing.
- **Decision:** Accepted. Informed the plan and the assumptions list.
- **Files/decisions informed:** `IMPLEMENTATION_PLAN.md` sections 1-2.
- **Verification:** Compared item by item against the PDF text.

### 1.2 Evidence guidance and implementation plan

- **Prompt:** "Based only on the assessment document, what evidence should I keep? Prepare an implementation plan in plan mode: phases, components, workflows, edge cases, tests, concurrency, deliverables. Inspect the project first; do not assume technology; list decisions needing my approval; save as IMPLEMENTATION_PLAN.md."
- **Response summary:** The AI found no project to inspect and asked what to do. Answer given: use the in-memory fallback, C# / .NET 10, SOLID, simple architecture, async, AAA tests. It then produced a plan with 16 proposed decisions (D1-D16).
- **Decision:** Plan approved by the candidate. Edited by the AI afterwards where building showed a better option (see 1.3).
- **Files/decisions informed:** `IMPLEMENTATION_PLAN.md`, `docs/DESIGN.md`.
- **Verification:** Candidate reviewed and approved the plan before implementation began.

### 1.3 Implementation

- **Prompt:** Plan approved; proceed with implementation (autopilot).
- **Response summary:** AI scaffolded the solution, implemented `CourseOffering`, `RegistrationService`, the directory and result types, 48 tests and the demo runner.

| AI suggestion or output | Outcome | Notes |
|---|---|---|
| Domain aggregate holds ids; service performs async eligibility lookups | **Accepted** | Keeps the domain free of I/O |
| Choose the promotion candidate before mutating | **Accepted** | Prevents a freed seat being left unfilled if a lookup fails; test added |
| Separate repository/store abstraction (plan) | **Rejected during build** | Would be a no-op for one in-memory offering; documented in design section 8 |
| Microsoft DI container in the runner (plan) | **Rejected during build** | Constructor injection is enough; avoids a package |
| Single `InvalidRequest` outcome for unknown learners (plan) | **Edited** | Added `UnknownLearner` for clarity |
| D7: dropping a waitlisted learner | **Decided by AI under autopilot** | Resolved as `NotEnrolled`; the plan had left it for the candidate. **Candidate should confirm or change.** |
| First draft of `Drop_IneligibleLearnerAtFront_...` test | **Rejected** | It did not exercise a skip and duplicated another test; removed and replaced by clearer tests |
| Fixture constructor with an odd default-prerequisite expression | **Edited** | Simplified to a single constructor |
| Initial draft of the concurrency test that mixed drops and enrolls used awkward delegate casts | **Edited** | Simplified |

- **Files informed:** everything under `src/` and `tests/`.

### 1.4 Documentation

- **Output:** `README.md`, `docs/DESIGN.md`, this file.
- **Verification:** Test names in the traceability table checked against the test project; run commands executed (see section 2).

## 2. Verification evidence for AI-assisted changes

| Check | Command / method | Result |
|---|---|---|
| Build and all tests | `dotnet test CourseWaitlist.slnx` | 48 passed, 0 failed |
| Tests detect a broken lock | Temporarily changed `SemaphoreSlim(1, 1)` to `(1000, 1000)`, ran `--filter "FullyQualifiedName~ConcurrencyTests"` | 4 of 4 failed; change reverted and `(1, 1)` confirmed restored |
| Demo behaves as designed | `dotnet run --project src/CourseWaitlist.Cli` | Output matched expected enroll, waitlist, duplicate, drop, repeated-drop and promotion results |
| Atomicity of drop plus promotion | `Drop_WhenWaitlistLookupFails_LeavesEnrollmentAndWaitlistUnchanged` | Passes |

## 3. Issues the AI introduced or missed (found on review)

- The plan listed D7 as open; the AI resolved it itself during implementation rather than waiting for the candidate.
- Known behavior left as a limitation, not a defect fix: a seat left open because every waitlisted learner was ineligible can be taken by a later enrollee (README limitations; pinned by a test).
- Concurrency tests rely on repetition and a start gate; they cannot prove the absence of races.

## 4. Candidate review notes (to be completed by the candidate)

- [ ] I read `CourseOffering.cs` and `RegistrationService.cs` and agree with the rules in design section 4.
- [ ] I confirm or change the D7 decision and the skip-and-retain policy.
- [ ] I re-ran `dotnet test CourseWaitlist.slnx` myself. Result: ______
- [ ] Anything I changed, rejected or found wrong in the AI output: ______
