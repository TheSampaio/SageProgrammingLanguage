# Known limitations (v1.1.0-rc.1)

This page lists what Sage does **not** guarantee or support yet. Each item is either rejected by the
compiler (safe but restrictive) or explicitly trusted (the programmer's responsibility). Detailed
contracts live in the linked documents; this list is the release-level summary.

## Platforms and toolchain

- Verified only on Windows x64 with GCC 15.2.0 (w64devkit) and .NET 8/10. Generated executables are
  named `.exe`. Linux and macOS are not tested; the HTTP std modules are Windows-only.
- GCC is required: generated C uses GNU statement expressions and `__attribute__((cleanup))`.
  C++ interop additionally needs `g++`.
- AddressSanitizer and UndefinedBehaviorSanitizer are unavailable in this toolchain (no `libasan`/
  `libubsan`). Memory behavior of generated code is validated with native allocation
  instrumentation instead; see [Phase 8 validation](validation-final-2026-10-26.md).
- The CI workflow (`.github/workflows/ci.yml`) targets a hosted Windows runner and has not been
  observed running yet.

## Memory safety (see [memory](memory.md#guarantees-and-limits-v0322) and [borrowing](borrowing.md))

- Everything inside `unsafe` and `extern` is trusted: raw pointers, legacy `new`/`delete`, handle
  adoption, native signatures and destructors.
- `str` is a C `char*` without an ownership or lifetime contract. Use `Text` for owned strings.
- Borrows are lexical and conservative: no borrows of resource structs, of fields or elements, no
  returned or field-stored borrows (S173, S175, S176). An owner declared outside a loop cannot be
  moved or deleted anywhere on the repeated path, including the loop condition (S145).
- Process termination (`exit`, `abort`, native crashes, runtime bounds failure S186) does not run
  scope cleanup.
- Moving a field or element out of an aggregate and whole resource-array transfers are rejected.

## Types and arithmetic (see [arithmetic](arithmetic.md))

- Integer literals are range-checked only when they directly initialize, are assigned to, passed as,
  or returned as a fixed-width integer (S113). Literals inside larger expressions and C interop
  aliases (`c_int`, `c_long`, ...) are not range-checked.
- Runtime integer overflow wraps (two's complement, `-fwrapv`); it is not detected. `INT_MIN / -1`
  and out-of-range float-to-integer `as` casts remain undefined in C and are not checked.
- Division by zero is rejected only for a constant zero divisor (S115); a runtime zero divisor is
  not checked.
- Mixed signed/unsigned arithmetic and comparisons follow C conversions (for example `-1 < 1u` is
  false after promotion to `u32`).
- There are no generics, enums, unions, closures, or `break`/`continue`.

## Modules and names

- Struct and resource type names are global across files; callables are scoped by direct `use`.
- Module discovery keys on file base names.

## Diagnostics and tooling

- The compiler stops at the first diagnostic; there are no warnings.
- `sage check` writes generated C to `obj/` and cannot detect toolchain-only errors (missing native
  symbols or libraries, a missing `main`). See [CLI](cli.md).
- Graphify does not index locals and re-analyzes the whole program on every build.
- The front end always runs fully; only native objects are cached incrementally.

## Interoperability

- C++ bindings are generated only for explicitly declared constructs; headers are not parsed.
  Exceptions abort unless the binding opts into `catch`. See [C++ interop](cpp-interop.md).
- Native ABI correctness (signatures, struct layout of opaque types, callback lifetimes) is trusted.
