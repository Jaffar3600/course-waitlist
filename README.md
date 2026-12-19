# Course Waitlist

Enrollment, dropping and FIFO waitlist promotion for **one course offering**, written in C# / .NET 10 with an in-memory store. There is no starter project, so this is the assessment's fallback service slice.

| Document | Purpose |
|---|---|
| [docs/DESIGN.md](docs/DESIGN.md) | Design specification, assumptions, acceptance-criteria traceability |
| [docs/AI_USAGE_RECORD.md](docs/AI_USAGE_RECORD.md) | AI prompt and use record, verification evidence |
| [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) | The approved plan this work followed |

## Prerequisites

- .NET SDK 10.0 (developed with 10.0.405)

## Setup and run

From the repository root:

```powershell
dotnet build CourseWaitlist.slnx
dotnet run --project src/CourseWaitlist.Cli      # prints a short enrollment/drop/promotion demo
```

## Run the tests

```powershell
dotnet test CourseWaitlist.slnx                                                # all tests
dotnet test CourseWaitlist.slnx --filter "FullyQualifiedName~ConcurrencyTests" # concurrency tests only
```

Last run: 48 passed, 0 failed.

## Layout

```
src/CourseWaitlist.Core    domain (CourseOffering), RegistrationService, learner directory, result types
src/CourseWaitlist.Cli     minimal demo runner, no business logic
tests/CourseWaitlist.Tests xUnit tests (unit, integration-style, concurrency)
```

## Limitations and follow-up risks

- **In-memory only.** State is lost on restart; there is no persistence or cross-process safety. The lock protects one process.
- **Single offering, single process.** The service owns one offering and one lock. Supporting several offerings would need one lock per offering and a repository.
- **Promotion happens only on a drop.** If the waitlist holds only ineligible learners when a seat opens, the seat stays open. A learner who later becomes eligible is not promoted until the next drop, and a new eligible enrollee can take the open seat ahead of them. This is pinned by a test (`Drop_OpenSeatWithOnlyIneligibleWaiters_CanBeTakenByLaterEligibleLearner`) and should be revisited if the business wants strict FIFO in that case.
- **Prerequisite rule is deliberately simple.** The learner must have completed every prerequisite course code (case-insensitive). No grades, co-requisites or equivalences, and it is not configurable.
- **Learner ids are opaque, case-sensitive strings.** `Asha` and `asha` are different learners.
- **Waitlisted learners cannot leave the waitlist.** Dropping a waitlisted learner returns `NotEnrolled`. The assessment only describes dropping enrolled learners.
- **No waitlist size limit** and no fairness policy beyond FIFO.
- **Concurrency tests assert invariants, not interleavings.** They are repeated 20 times with a start gate to raise contention, but thread scheduling cannot be controlled, so they raise confidence rather than prove correctness. Disabling the lock makes all four fail.
