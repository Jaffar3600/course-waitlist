# Design Specification: Course Waitlist

Scope: enrollment, drop and FIFO waitlist promotion for **one course offering**, in-memory, single process. Everything else in the assessment's out-of-scope list is excluded.

## 1. Service boundary

`RegistrationService` is the only entry point. It has three operations:

| Operation | Purpose |
|---|---|
| `EnrollAsync(learnerId)` | Enroll, join the waitlist, or explain why not |
| `DropAsync(learnerId)` | Drop an enrolled learner and promote the next eligible waitlisted learner |
| `GetSnapshotAsync()` | Point-in-time copy of enrolled and waitlisted ids |

It depends on `CourseOffering` (state and invariants) and `ILearnerDirectory` (learner lookup). Nothing else is exposed.

## 2. Data and API design

**Types** (`src/CourseWaitlist.Core`)

- `CourseOffering`: code, capacity, prerequisite codes, ordered enrolled list, ordered waitlist. Enforces invariants; throws `InvalidOperationException` if a caller breaks them. No I/O.
- `Learner`: id plus completed course codes (immutable).
- `ILearnerDirectory` / `InMemoryLearnerDirectory`: async lookup by id.
- `EnrollmentResult(EnrollmentOutcome, Message, WaitlistPosition?)` and `DropResult(DropOutcome, Message, PromotedLearnerId?)`.
- `OfferingSnapshot(Code, Capacity, EnrolledLearnerIds, WaitlistedLearnerIds)`.

**Outcomes**

| Operation | Outcomes | State changed? |
|---|---|---|
| Enroll | `Enrolled`, `Waitlisted` | Yes |
| Enroll | `AlreadyEnrolled`, `AlreadyWaitlisted`, `NotEligible`, `UnknownLearner`, `InvalidRequest` | No |
| Drop | `Dropped` (with optional promoted learner) | Yes |
| Drop | `NotEnrolled`, `InvalidRequest` | No |

Expected business outcomes are returned as results, each with a human-readable message. Exceptions are reserved for programmer errors (null or blank ids and non-positive capacity at construction, calls that would break an invariant).

## 3. Invariants

1. `enrolled count <= capacity` at all times.
2. A learner appears at most once in the enrolled list and at most once in the waitlist.
3. A learner is never both enrolled and waitlisted.
4. Waitlist order is join order and never changes except by removing an entry.
5. A rejected or no-op request changes nothing.
6. A seat freed by a drop is filled in the same atomic step whenever an eligible waitlisted learner exists.

`CourseOffering` enforces 1 to 4 itself. `RegistrationService` provides 5 and 6.

## 4. Business rules and assumptions

| Topic | Rule | Source |
|---|---|---|
| Prerequisite rule | A learner is eligible if they have completed **every** prerequisite course code of the offering (case-insensitive). No prerequisites means everyone is eligible. | Assumption (document leaves the rule open) |
| Eligibility timing | Checked at enroll time **and again at promotion time**, using current learner data | Assumption |
| Ineligible learner at the front of the queue | **Skipped and retained**: they keep their original place, and the first eligible learner behind them is promoted | Assumption (document requires a stated policy) |
| Nobody eligible on the waitlist | The drop still succeeds; the seat stays open | Consequence of the policy above |
| Ineligible learner requests enrollment | Rejected with `NotEligible`, whether or not the course is full. Never waitlisted. | Assumption, from "eligible learners join the waitlist" |
| Duplicate enroll requests | Return `AlreadyEnrolled` or `AlreadyWaitlisted` (with position); no new record | Document |
| Repeated or invalid drop | Returns `NotEnrolled` or `InvalidRequest`; no state change | Document |
| Dropping a waitlisted learner | Treated as `NotEnrolled`; they stay on the waitlist | Assumption (document only covers enrolled learners) |
| Unknown learner on enroll | `UnknownLearner`; a learner missing at promotion time is treated as ineligible (skipped, retained) | Assumption |
| Learner ids | Opaque, case-sensitive; blank ids are invalid | Assumption |
| Waitlist size | Unlimited | Assumption |
| Ordering | By insertion order in a list, never by timestamp | Design choice |

## 5. Enrollment workflow

1. Blank id gives `InvalidRequest`.
2. Acquire the lock.
3. Already enrolled gives `AlreadyEnrolled`; already waitlisted gives `AlreadyWaitlisted`.
4. Look up the learner; missing gives `UnknownLearner`.
5. Prerequisites not met gives `NotEligible`.
6. Seat free: enroll, return `Enrolled`.
7. Otherwise append to the waitlist, return `Waitlisted` with the 1-based position.

## 6. Drop and promotion workflow

1. Blank id gives `InvalidRequest`.
2. Acquire the lock.
3. Learner not enrolled gives `NotEnrolled`.
4. **Find the promotion candidate first (read-only):** walk the waitlist in order, look up each learner and take the first who is eligible now. Ineligible learners are skipped and left in place.
5. Remove the dropped learner, then promote the candidate if there is one.
6. Return `Dropped`, naming the promoted learner or stating that the seat is open.

Step 4 runs before any mutation. If a learner lookup fails, nothing has changed, so a freed seat cannot be left unfilled by a mid-operation failure (covered by `Drop_WhenWaitlistLookupFails_LeavesEnrollmentAndWaitlistUnchanged`).

## 7. Concurrency and persistence

- State lives in memory in one `CourseOffering`; there is no persistence.
- Every operation, including snapshot reads, takes a single `SemaphoreSlim(1, 1)`, which is async-friendly. Duplicate, capacity and promotion check-then-act sequences are therefore atomic, and a drop plus its promotion cannot be interleaved with another enrollment.
- `CourseOffering` returns copies of its lists, so callers cannot mutate live state.
- Not used: optimistic concurrency or versioning. It adds machinery with no benefit for one in-memory offering in one process.
- No starter existed, so there was no existing locking pattern to preserve.

## 8. Tradeoffs and deviations from the approved plan

| Plan item | What was built | Why |
|---|---|---|
| Separate store/repository abstraction | The service owns the single `CourseOffering` instance; only `ILearnerDirectory` is abstracted | A repository with a no-op save would be speculative for one in-memory offering |
| Microsoft DI container in the runner | Plain constructor injection, no container | The runner is a few lines; a container adds a package for no benefit |
| Outcome list had only `InvalidRequest` | Added `UnknownLearner` | A distinct, clearer result than a generic invalid request |
| D7 (waitlisted learner dropping) open | Resolved as `NotEnrolled`, no state change | Smallest behavior that matches the document; flagged as a limitation |

## 9. Acceptance-criteria traceability

| AC | Covered by |
|---|---|
| 1 Enroll when capacity and prerequisite met | `EnrollmentTests.Enroll_WithSeatAvailable_EnrollsLearner`, `Enroll_FillsExactCapacity_ThenNextLearnerIsWaitlisted`, `Enroll_OfferingWithoutPrerequisites_EnrollsAnyKnownLearner` |
| 2 Waitlist once when full; no duplicate records | `Enroll_WhenFull_AssignsWaitlistPositionsInJoinOrder`, `Enroll_Twice_...`, `Enroll_WhileAlreadyWaitlisted_...`, `ConcurrencyTests.ParallelDuplicateEnrollments_...` |
| 3 Drop promotes earliest eligible | `DropAndPromotionTests.Drop_PromotesEarliestWaitlistedLearner`, `ConsecutiveDrops_PromoteInFifoOrder`, `RegistrationScenarioTests.FullScenario_...` |
| 4 Ineligible never enrolled or promoted; policy applied consistently | `Enroll_Ineligible...` (2 tests), `Enroll_LearnerMissingOnePrerequisite_IsRejected`, `Drop_IneligibleLearnerAheadOfEligibleOne_...`, `Drop_SkipPolicyIsAppliedConsistentlyAcrossDrops`, `Drop_RetainedLearnerWhoBecomesEligible_...`, `Drop_AllWaitlistedLearnersIneligible_...`, `Promotion_RechecksEligibility_...` |
| 5 Invalid requests and duplicate drops are clear and safe | `Enroll_BlankLearnerId_...`, `Enroll_UnknownLearner_...`, `Drop_Twice_...`, `Drop_LearnerNeverEnrolled_...`, `Drop_WaitlistedLearner_...`, `Drop_BlankLearnerId_...`, `Drop_WhenWaitlistLookupFails_...`, `AssertInvariantsAsync` checks |
| 6 Required test coverage and concurrency test | All of the above plus `ConcurrencyTests` (4 tests, each repeated 20 times); `CourseOfferingTests` for invariants |
| 7 AI use recorded | [AI_USAGE_RECORD.md](AI_USAGE_RECORD.md) |
