# Sage 1.1.0-rc.1 release notes

**Status: Release Candidate.** Implementation for the v1.1.0 scope is complete on the verified
platform; the release depends on validations this environment cannot perform (see "Pending").

## What Sage 1.1 is

A statically typed, module-based language with structs and functions that compiles to C11 and then
to a native executable with GCC. Safe Sage has no raw pointers or manual memory management:
ownership, moves, lexical borrows and deterministic cleanup of native resources are checked before
any C is generated. C interop uses explicit `extern` declarations and `unsafe`; C++ interop goes
through generated `extern "C"` adapters. Diagnostics are available as versioned JSON, and
`sage check` validates programs without a native toolchain.

## Changes since 0.39.1

- **CLI:** `sage check`, `sage --help`, [CLI reference](cli.md).
- **Diagnostics:** JSON `schemaVersion` 1.1 and `category`; `S901` for internal compiler errors.
- **Soundness fixes (breaking for invalid programs only):** loop-condition moves (S145), integer
  literal ranges (S113), comparison typing (S114), constant division by zero (S115), recursive
  structs (S116), defined signed overflow (`-fwrapv`). See [arithmetic](arithmetic.md).
- **Quality:** whole-suite runner, deterministic front-end mutation fuzzing, CI workflow,
  [changelog](../CHANGELOG.md), [known limitations](known-limitations.md).

## Compatibility

Valid 0.39 programs keep their meaning. Programs rejected by S113-S116 or the new S145 case were
truncating constants, failing in GCC, or had undefined behavior or double release. JSON diagnostic
consumers keep working: fields were only added. The first build after upgrading recompiles every
native object because the compiler version and C flags are part of the cache key.

## Verified

See [validation record](validation-v1.1.0-rc.1-2026-12-19.md): Debug and Release builds, the full
regression suite in both, and front-end fuzzing, on Windows 11 x64 with GCC 15.2.0.

## Pending before "Release Ready"

- First green run of `.github/workflows/ci.yml` on a hosted runner.
- ASan/UBSan runs on a toolchain that ships the sanitizer runtimes (for example GCC or Clang on Linux).
- Linux/macOS support is not claimed; the hosted runner is Windows only.
- Distribution artifacts (`dotnet publish` output with `std/` and `Runtime/include`) have not been
  packaged as release assets.
