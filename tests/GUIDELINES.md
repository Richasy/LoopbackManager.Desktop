# Test Design Guidelines

## Scope

These guidelines govern designing, reviewing, and maintaining automated tests in `LoopbackManager.Desktop`. **Must** indicates requirements for safety, trustworthiness, and maintainability; **should** and **prefer** indicate defaults that can be adapted when justified by risk.

## 1. Choose Behaviors Worth Protecting

- Every test must protect a concrete behavioral contract or plausible regression risk (for example: losing hidden exempt SIDs on full-set save, writing without a trusted inventory, committing edits made mid-save, stale loads overwriting newer loads, or recycled rows targeting a stale store).
- Assert observable outcomes: returned values, reactive state transitions, captured save payloads, or accessibility state/actions. Derive expectations from the contract or an independent oracle, never by mirroring production code back into assertions.
- Review existing tests before adding a new case. Extend an existing test when it already owns the contract instead of duplicating setup.
- Do not write mechanical tests for getters, data containers, constants, every resource string, exhaustive error-code mapping matrices, or behavior owned by Sprout/.NET. Simple code only earns a test when it participates in a non-trivial invariant or documented regression.

### Required Value Review Before Adding a Test

Before implementing any proposed test (including one suggested by an AI assistant), resolve these checks:

1. **Contract & consequence**: What observable contract is protected, what plausible bug would break it, and why does that failure matter? Code churn or test-count padding is not a justification.
2. **Distinct evidence**: How does this case differ from existing tests, and why is extending an existing test insufficient?
3. **Independent assertion**: How do the assertions separate the intended behavior from the buggy behavior without simply confirming that a fake ran?
4. **Reachable boundary**: For concurrency, cancellation, or recovery tests, how does execution deterministically reach the overlap or failure window? Do not add tests that could pass without entering the target condition.
5. **Proportionate scope**: Is this the smallest reliable boundary without speculative test frameworks or duplicated production logic?

Keep the essential rationale in a short purpose comment on the test rather than in separate paperwork. Re-read the finished assertions after running; a green run alone does not validate test design.

## 2. Organize Files and Manage Overlap

- Group test classes around behavioral boundaries (such as store state/concurrency contracts or mounted row rebinding), not mechanically one-to-one with every production type.
- Include a brief class-level comment describing the suite's focus when helpful.
- Merge cases or use `[DataRow]` parameterization when setup, flow, and invariants substantially overlap; split when failure attribution becomes mixed.
- Keep shared test doubles small and local unless genuinely needed across suites. Avoid speculative base classes or generic test engines.

## 3. Keep Intent Clear and Methods Focused

- Give every test a clear scenario-and-outcome name and a concise comment explaining the protected behavior or regression risk when the name alone leaves intent ambiguous.
- Keep preconditions, actions, and principal assertions directly readable in the test method; extract small helpers only when they clarify setup without hiding what is being tested.
- Compound tests are welcome when they protect one coherent lifecycle or recovery invariant (for example: failed save keeps pending edits, banner dismisses, retry succeeds and commits). Split unrelated scenarios into separate tests.

## 4. Select Boundaries, Test Doubles, and Host Safety

- Prefer the lowest-cost boundary that establishes the claim:
  - Store state, filtering, concurrency, and full-set save safety -> headless `AppStore` tests over a fake `ILoopbackService`.
  - Mounted control identity, accessibility state, and row recycling -> headless Sprout control mount + `SemanticsNode` checks.
  - Real rendering, wheel/input behavior, and packaged runtime checks -> `sprout-devtools` inside the Hyper-V VM.
- **Host safety (mandatory)**: Automated tests must **never** call Windows FirewallAPI write APIs or mutate the host machine's loopback configuration. All save and error-path tests must substitute `ILoopbackService` with an in-memory fake.
- Be explicit about what a fake replaces: passing `FakeLoopbackService` proves store logic and payload composition, not Win32 marshalling or MSIX packaging.

## 5. Reliable Oracles, Determinism, and Honest Maintenance

- For mutating operations, assert the actual resulting payload and state transitions (such as preserved hidden SIDs and committed vs. pending baselines), not just a boolean return value.
- Synchronize async overlap deterministically using `TaskCompletionSource` barriers and bounded timeouts (`WaitAsync`), never arbitrary `Task.Delay` sleeps.
- Keep tests completely independent so they can run, rerun, and filter in any order.
- Fix root causes of flakiness instead of retrying until green.
- Update, merge, or remove tests when behavior changes or duplication accumulates. Report exact commands, passed/failed/skipped counts, and which boundaries were real vs. faked.
