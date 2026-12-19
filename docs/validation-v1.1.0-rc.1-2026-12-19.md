# v1.1.0 audit and release-candidate validation - 2026-12-19

Starting point: `develop` at `012c417`, Sage 0.39.1. Environment: Windows 11 Pro x64
(10.0.26300), GCC 15.2.0 (w64devkit), .NET SDK building `net8.0`.

## Audit summary

Requirement states against the v1.1.0 brief. "Implemented" means verified by an executable test.

| Area | State | Evidence / gap |
| --- | --- | --- |
| Modules, imports, visibility, name resolution | Implemented | `module-*.ps1`, `native-symbol-collisions.ps1`; struct names stay global |
| Structs, functions, variables, control flow, scopes | Implemented | Sandbox programs; no `break`/`continue`, enums or generics |
| Type checking | Partial, fixed | Literal ranges, comparisons, constant division by zero, recursive structs were unchecked; fixed as S113-S116 |
| Ownership, move/copy | Implemented, fixed | Loop-condition moves escaped S145 (double release); fixed |
| Borrow checking | Implemented (conservative, lexical) | `memory-borrow*.ps1`, `memory-escaping-borrows.ps1`; no field/temporary/returned borrows (rejected) |
| Deterministic destruction | Implemented | `memory-cleanup.ps1`, resource tests with allocation instrumentation |
| Typed IR / CFG / IR verifier | Not applicable as separate layers | Analysis runs on the typed AST with path-merged ownership states; no evidence that a new IR is needed for the supported subset |
| C backend | Implemented, fixed | Signed overflow was C UB; `-fwrapv` added. No sanitizer runtime available |
| FFI C | Implemented | `native-*.ps1`, `docs/native-boundaries.md` |
| FFI C++ (P1) | Implemented for declared constructs | `cpp-*.ps1` |
| Structured diagnostics | Implemented, extended | `schemaVersion`, `category`, S901 added |
| Semantic API (P1) | Implemented via Graphify CLI | `graphify query symbol/refs/...`; types of locals not indexed |
| CLI | Partial, fixed | No `check` or `--help`; added |
| Tests / runner / CI | Partial, fixed | No single runner or CI; added `run-all.ps1` and a workflow |
| Fuzzing | Absent, added | `frontend-robustness.ps1` |
| Sanitizers | Not available | w64devkit ships no `libasan`/`libubsan` |
| Changelog, limitations, CLI docs | Absent, added | `CHANGELOG.md`, `known-limitations.md`, `cli.md` |
| AI-first benchmark (P1) | Not started | Needs a controlled agent harness; no measured claim is made |

## Defects found and fixed

| Defect | Reproducer (accepted before) | Fix |
| --- | --- | --- |
| Outer owner moved in loop condition | `while (take(f)) {}` | Condition analyzed on the repeated path (S145) |
| Literal truncation | `var x: i8 = 300;` | S113 |
| Untyped comparison | `a == b` on structs (GCC error), `n == true` | S114 |
| Constant division by zero | `x / 0` | S115 |
| Infinite-size struct | `struct P { next: P; }` (GCC error) | S116 |
| Signed overflow UB in generated C | `x++` at `i32` max | `-fwrapv` |

Each rejected case has a regression in `tests/language-soundness.ps1`; before the fix the same
sources passed `sage check` (recorded during the audit with the 0.39.1 front end plus `check`).
The `-fwrapv` flag has no behavioral test: at GCC's default `-O0` wrapping already happens, so only
code review covers it.

## Regression results

| Version | Configuration | Scripts | Sandbox programs | `[PASS]` | Failures |
| --- | --- | --- | --- | --- | --- |
| 0.39.1 (baseline) | Debug, Release | 52 | 30 | 305 | 0 |
| 0.40.0 | Debug, Release | 53 | 30 | 305 | 0 |
| 0.41.0 | Debug, Release | 54 | 30 | 305 | 0 |
| 1.1.0-rc.1 | Debug, Release | 54 | 30 | 305 | 0 |

Front-end fuzzing: 1,736 deterministic mutations (seeds 1, 7, 20261218) produced no internal
error, tool failure, non-JSON output, or silent failure.

Distribution: `dotnet publish -c Release` output contains `std/*.sg` and `Runtime/include/*.h`,
reports `v1.1.0-rc.1 (Release Candidate)`, and built and ran an interpolation program from an
unrelated directory.

## Not verified

- CI workflow execution on a hosted runner.
- ASan/UBSan, Linux, macOS.
- Benchmarks were not re-measured; the last measurement is in
  [Phase 8 validation](validation-final-2026-10-26.md) (0.38.1).
- AI-first agent efficiency (brief section 14).

## Classification

**Release Candidate**: P0 scope implemented and tested on the verified platform; release depends
on the unverified items above.
