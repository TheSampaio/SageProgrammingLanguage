# Command-line interface (v0.40.0)

`sage` is the compiler driver. Run it as `dotnet Sage.dll <arguments>` or through a wrapper named
`sage`. `sage --help` prints the same summary.

## Commands

| Command | Effect | Exit status |
| --- | --- | --- |
| `sage new <name>` | Creates `<name>/src/main.sg`. | 0, or 1 on failure |
| `sage build` | Compiles `src/main.sg` of the current directory and its imports to `bin/<project>.exe`. | 0, or 1 on any failure |
| `sage run` | `build`, then runs the executable. | the application's exit status, or 1 if compilation fails |
| `sage <file.sg>` | Builds and runs one source file; the project root is the nearest ancestor with `src/` or `std/`. | as `run` |
| `sage check [file.sg]` | Lexes, parses, analyzes and generates C for `file.sg` (default `src/main.sg`) and its imports. Does not invoke GCC, link, or run. | 0 if the program is valid, 1 otherwise |
| `sage graphify build\|query ...` | Builds or queries the semantic index; see [Graphify](graphify.md). | 0, or 1 on failure |
| `sage --version`, `-v` | Prints `Sage Compiler v<version> (<channel>)`. | 0 |
| `sage --help`, `-h`, `help` | Prints usage. | 0 |

`check` is the fast validation path for editors, CI, and agents: it reports the same diagnostics as
`build` for every language rule, and prints `Check passed: <path> (<n> modules)` on success
(nothing in JSON mode). It still writes the generated C and headers to `obj/`, but it never produces
an executable. Errors that only the native toolchain can detect (for example a declared C function
that does not exist in its header, or a missing library) appear only with `build`/`run`. A program
without `func main` passes `check` and fails at link time.

## Options

| Option | Effect |
| --- | --- |
| `--diagnostics human\|json` (or `--diagnostics=...`) | Diagnostic format; see [diagnostics](diagnostics.md). JSON prints one object per line on stdout and nothing else. |
| `--clean` | Discards cached native objects and rebuilds every translation unit; see [incremental builds](incremental-build.md). |
| `--verbose` | Prints the pipeline steps and module graph. Do not combine with `--diagnostics json`. |

Options may appear anywhere on the command line.

## Exit status

`0` means success. `1` means a language diagnostic, a tool failure (`S900`), or an internal compiler
error (`S901`). `run` and `sage <file.sg>` return the application's own status once it runs, so a
nonzero status there may come from the program; use `check` or `build` when only compilation
matters. See [CLI exit status](cli-exit-status.md).

## Validation

`tests/cli-exit-codes.ps1` covers `--help`, `--version`, `check` (file and project, human and JSON,
success and failure, and that no executable is produced), `build`, `run`, and status propagation.
