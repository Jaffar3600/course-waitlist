# Implementation Plan: Course Registration & Waitlist (single offering)

> **Status: APPROVED and implemented.** Deviations from this plan are listed in `docs/DESIGN.md` section 8 (no repository abstraction, no DI container, added `UnknownLearner` outcome, D7 resolved as `NotEnrolled`).

---

## 0. Project inspection result

- No starter project was found (working folder empty, no registered repositories).
- `Course-Registration-Rubric-Score.md` is inaccessible. **Its criteria are not assumed anywhere in this plan.**
- User confirmed: use the assessment's **fallback** (small service/CLI, in-memory store), **C# / .NET 10**, SOLID where appropriate, simple architecture, async where beneficial, DI only where justified, AAA-style unit tests.
- Because there is no starter, there are no existing conventions or concurrency patterns to preserve. The "preserve starter's locking pattern" criterion does not apply; a concurrency approach must be chosen and justified (see §7).

---

## 1. Confirmed requirements (from the assessment document)

| ID | Requirement |
|---|---|
| R1 | One course offering only; enroll, drop, FIFO waitlist promotion |
| R2 | A learner may enroll only once; duplicate requests create no duplicate records |
| R3 | Enroll succeeds when capacity remains and prerequisite rule is met |
| R4 | When full, an eligible learner joins the waitlist once |
| R5 | Drop of an enrolled learner frees a seat and promotes the earliest **eligible** waitlisted learner |
| R6 | Ineligible learners are never enrolled or promoted; skip-vs-retain policy is documented and applied consistently, including when they reach the front |
| R7 | Invalid requests and repeated drops return clear results and never corrupt enrollment, capacity, or waitlist state |
| R8 | Tests cover: available capacity, full capacity, duplicates, FIFO promotion, prerequisite failure, invalid/repeated drops; concurrency test only where practical |
| R9 | AI used for ≥1 engineering activity; record prompts, response summary, accepted/edited/rejected, verification |
| R10 | Out of scope: frontend, catalog, payments, identity, multi-term, deployment, new DB, configurable policy engine, multiple scenarios |
| R11 | No secrets/sensitive data in prompts or records |
| R12 | Deliverables: runnable code + tests, design spec, AI record, setup/run instructions, limitations summary |

---

## 2. Decisions requiring your approval

Each has a **proposal**. Nothing is final until you approve.

| # | Decision | Proposal | Why |
|---|---|---|---|
| D1 | Prerequisite rule | Eligible if the learner has completed **all** prerequisite course codes of the offering (completed codes held on the learner record). No prerequisites → everyone eligible. | Simplest explainable/testable rule; document doesn't define one |
| D2 | Ineligible learner at queue front | **Skip but retain**: stays in original position; next eligible learner promoted | Document permits either; retaining keeps their place if eligibility is later fixed. Alternative: remove from waitlist |
| D3 | Eligibility timing | Checked at **join/enroll time** and again at **promotion time** | Eligibility can change; ineligible learners must never be promoted |
| D4 | Ineligible learner requests enrollment when full | **Rejected** (not waitlisted) with prerequisite-failure result | AC2: only *eligible* learners join the waitlist |
| D5 | Already enrolled requests enroll | "AlreadyEnrolled" result; no state change | R2 |
| D6 | Already waitlisted requests enroll | "AlreadyWaitlisted" with position; no state change | R2/R4 |
| D7 | Dropping a waitlisted (not enrolled) learner | Needs your choice: (a) invalid/"not enrolled" result, or (b) remove from waitlist with no seat change | Document only describes dropping enrolled learners |
| D8 | Repeated drop / unknown learner | Distinct "NotEnrolled" result; no state change | R7 |
| D9 | Result style | Result object with outcome enum + message for expected business outcomes; exceptions only for programmer errors (null/blank ids, non-positive capacity at construction) | Explicit outcomes, no exceptions as control flow |
| D10 | Waitlist size limit | None | Not mentioned |
| D11 | Solution shape | Class library (domain + service + in-memory store) + xUnit tests + minimal console runner | Fallback allows service or CLI |
| D12 | Console runner needed? | Tiny demo runner only, no business logic; droppable if you prefer tests-only | "Runnable code" |
| D13 | Test framework | xUnit | Common .NET default; no existing convention |
| D14 | DI | Microsoft.Extensions.DependencyInjection only in the runner; service depends on interfaces for store/learner lookup | DI justified by testability |
| D15 | Ordering | Insertion sequence, not timestamps | Avoids clock-based ordering bugs |
| D16 | Learner data source | In-memory learner records (id + completed course codes) seeded by tests/runner | No identity integration allowed |

---

## 3. Phases

1. **Foundations and spec** – solution, projects, test project; design spec skeleton with approved decisions; start AI usage record at the first AI prompt.
2. **Domain model** – offering (capacity, prerequisites), learner, enrollment, waitlist entry, outcome types; invariants enforced in the domain.
3. **Enrollment workflow** – capacity → enroll; full → waitlist; duplicate/ineligible/invalid handling.
4. **Drop and promotion** – drop enrolled, free seat, promote earliest eligible, skip-and-retain, no-eligible-candidate case.
5. **Concurrency safety** – serialize state-changing operations; focused concurrency test.
6. **Runner (optional) and docs** – demo runner, setup/run instructions, limitations.
7. **Independent review and verification** – review all AI-assisted changes against invariants, run full suite, finalise AI record and design spec.

---

## 4. Components and responsibilities (proposed)

| Component | Responsibility |
|---|---|
| Offering / enrollment aggregate | Owns capacity, enrolled set, ordered waitlist; enforces invariants; no I/O |
| Eligibility rule | Single fixed prerequisite check (not configurable) |
| Registration service | Entry point: Enroll, Drop; orchestrates validation, rule, domain, store, locking; returns results |
| Store abstraction + in-memory impl | Loads/saves offering state and learner records |
| Result/outcome types | Enrolled, Waitlisted, AlreadyEnrolled, AlreadyWaitlisted, NotEligible, NotEnrolled, InvalidRequest, plus promoted-learner info |
| Console runner (optional) | Seeds data, demonstrates scenarios |

Interfaces only where tests/DI need them (store, learner lookup).

---

## 5. Workflows

### 5.1 Enrollment
1. Validate request; invalid → InvalidRequest, no change.
2. Take offering lock.
3. Already enrolled → AlreadyEnrolled; already waitlisted → AlreadyWaitlisted.
4. Check prerequisites; fail → NotEligible, no change.
5. Seats remain → enroll.
6. Else → append to waitlist end → Waitlisted (position).
7. Persist, release lock.

### 5.2 Drop
1. Validate request.
2. Take lock.
3. Not enrolled → NotEnrolled (repeated drop, unknown learner); no change. (Waitlisted learner per D7.)
4. Remove from enrolled → seat free.
5. Run promotion.
6. Persist, release lock; result reports who (if anyone) was promoted.

### 5.3 FIFO promotion
1. Walk waitlist in join order from the front.
2. Re-check eligibility for each.
3. First eligible → move to enrolled; stop.
4. Ineligible entries skipped and **retained** in place (D2).
5. None eligible → seat stays open; drop still succeeds; result says no promotion.
6. At most one promotion per freed seat.

### 5.4 Duplicate handling
Detected inside the lock against the single source of truth (enrolled set + waitlist); informative outcome, no state change.

---

## 6. Edge cases and failure scenarios

- **Capacity/queue:** last seat filled then next goes to waitlist; drop with empty waitlist; all waitlisted ineligible; first ineligible/second eligible; consecutive drops promote in FIFO order; drop of just-promoted learner.
- **Invalid input:** null/blank/whitespace id; unknown learner; zero/negative capacity at creation.
- **Duplicates:** enroll twice; waitlist twice; enroll while waitlisted; drop twice; drop never-enrolled.
- **Consistency:** rejected operations leave state unchanged; enrolled ≤ capacity; no learner in both lists; seat never freed without promotion being applied (atomic under lock, validate before mutating).
- **Concurrency:** N parallel enrolls for < N seats; same learner duplicate parallel enrolls; drop racing an enroll for the freed seat.

---

## 7. Concurrency and consistency (needs approval)

No starter → no pattern to preserve. Proposal:
- One **async-friendly mutual-exclusion lock** per offering (one offering in scope) around all state-changing operations.
- Check-then-act (duplicate, capacity, promotion) entirely inside the lock.
- State exposed to callers as **snapshots**, not live collections.
- In-memory only; no durability (documented limitation).
- Not proposed: optimistic concurrency/versioning (extra machinery, no benefit here).

---

## 8. Test plan

**Unit (AAA, one behaviour per test):** enrollment with capacity (incl. exactly full, no-prereq offering); full capacity → waitlist with position; duplicates (enroll/waitlist/enroll-while-waitlisted); prerequisite failure (seat free, when full, partial prereqs); FIFO promotion (single, multiple drops in order); skip policy (front ineligible skipped+retained, all ineligible, consistent across repeated drops); drop validity (invalid id, unknown, never enrolled, repeated – no second seat/promotion); invariants after every rejected op; eligibility rule in isolation.

**Integration (service + in-memory store, no mocks):** full fill/waitlist/drop scenario; eligibility re-check at promotion when learner data changes after joining.

**Concurrency (focused, where practical):** parallel enrolls over limited capacity → exactly capacity enrolled, rest waitlisted, no duplicates; parallel duplicate requests from one learner → one record. Assert invariants, not interleavings; document flakiness risk.

**Out of scope:** frontend, persistence, performance, multi-offering.

---

## 9. Evidence to maintain (from the assessment document only; rubric not assumed)

- Approved assumptions D1–D16 in the design spec, incl. ineligible-at-front policy.
- AC1–AC7 → test/file traceability table.
- Captured test output (full suite + concurrency) with exact commands.
- AI usage record per interaction: sanitised prompt, response summary, accepted/edited/rejected + why, files/decisions informed, verification; include at least one edited/rejected example and what review caught.
- Independent verification notes (manual review, any AI errors found).
- Limitations and follow-up risks.
- Sensitive-data check on prompts/records.

---

## 10. Deliverables

| Deliverable | Planned location |
|---|---|
| Runnable code + tests | .NET 10 solution: library, xUnit tests, optional runner |
| Design specification | `docs/DESIGN.md` (boundary, data/API, invariants, promotion rule, concurrency, assumptions/tradeoffs, AC traceability) |
| AI prompt and use record | `docs/AI_USAGE_RECORD.md` |
| Setup/run + test commands | `README.md` |
| Limitations/follow-up risks | `README.md` section or `docs/LIMITATIONS.md` |

---

## 11. Out of scope

Frontend, catalog, payments, identity, multi-term, deployment, new database, configurable policy engine, multiple offerings, greenfield/brownfield/ambiguous variants.

---

## 12. Open items before implementation

1. Approve/change D1–D16 (especially D1, D2, D4, D7, D9, D12).
2. Approve concurrency approach (§7).
3. Share the rubric when available to check §9 against it.
4. Confirm where the .NET project should be created (currently an empty chat folder).
