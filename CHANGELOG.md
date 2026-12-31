# Changelog

All notable changes to the Sage compiler. Versions follow [Semantic Versioning](https://semver.org/).
History before 0.40.0 is recorded in the Git log and in `docs/validation-*.md`.

## [1.1.0-rc.2] - 2026-12-30

### Added
- Conditional expressions (`condition ? whenTrue : whenFalse`), including in string
  interpolation. See [conditional expressions](docs/arithmetic.md#conditional-expressions).

### Fixed
- Ownership analysis accounts for the skipped right operand of `&&` and `||`.

## [1.1.0-rc.1] - 2026-12-19

Release candidate for the first stable line. No language feature was added; this version closes
soundness gaps found by the v1.1.0 audit and adds release infrastructure. See the
[release notes](docs/release-notes-1.1.0.md) and [known limitations](docs/known-limitations.md).

### Added
- `CHANGELOG.md`, [known limitations](docs/known-limitations.md), release notes, and a GitHub
  Actions workflow running the whole suite in Debug and Release on Windows.

## [0.41.0] - 2026-12-19

### Fixed (breaking: previously accepted invalid programs are rejected)
- Moving or deleting an outer owner in a `while`/`for` condition is rejected (S145). The condition
  runs on every iteration, so the program released the resource more than once.
- Integer literals must fit their fixed-width destination (S113); `var x: i8 = 300;` was truncated.
- Comparisons require compatible operands (S114); struct comparisons failed in GCC and `i32 == b8`
  compared C representations.
- Integer division or remainder by a constant zero is rejected (S115).
- By-value recursive structs, direct or through arrays and other structs, are rejected (S116)
  instead of failing in GCC.
- Generated C is compiled with `-fwrapv`: signed overflow wraps instead of being C undefined behavior.

### Added
- [Arithmetic, literals and comparisons](docs/arithmetic.md) specification and
  `tests/language-soundness.ps1`.

## [0.40.0] - 2026-12-19

### Added
- `sage check [file.sg]`: analysis and C generation without the native toolchain.
- `sage --help` / `-h` / `help`, and the [CLI reference](docs/cli.md).
- JSON diagnostics carry `schemaVersion` (`1.1`) and a stable `category`.
- `S901` reports unexpected compiler exceptions (compiler bugs), separate from tool failures (`S900`).
- `tests/run-all.ps1` (whole suite runner) and `tests/frontend-robustness.ps1` (deterministic
  mutation fuzzing of the front end).
