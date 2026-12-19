# Sage Programming Language

<p align="center">
<img src="Assets/Images/sage-programming-language-logo.png" alt="Sage Logo">
</p>

**Sage** is a statically typed, compiled programming language designed for high-performance applications and systems development.
The compiler is implemented in **C# (.NET 8)** and operates as a full toolchain: it **transpiles** Sage source code (`.sg`) into optimized **C11** code and then orchestrates a native C compiler (GCC) to produce a standalone **Windows Executable (`.exe`)**.

The project strictly follows **SOLID principles** and **Clean Code** architecture, utilizing the **Visitor Pattern** for AST traversal, semantic analysis, and code generation.

## Core Features

* **Native Compilation:** Handles the entire build process from source to optimized binary (`.exe`).
* **Pointer Boundary:** Raw pointers (`T*`) are restricted to `unsafe` contexts and FFI. This is not yet an ownership or lifetime guarantee.
* **Local Ownership and Borrowing:** Heap-reference initialization transfers ownership, and scope exit releases owned allocations automatically. Explicit borrowed parameters and lexical local bindings provide shared or mutable access for supported scalar/struct values; see [borrowing semantics](docs/borrowing.md) and [memory semantics](docs/memory.md).
* **Explicit FFI Boundaries:** `extern` blocks use C interop aliases (`c_int`, `c_size_t`, `c_char`, …) and opaque types (`type FILE;`). Direct calls require `unsafe`; see [native boundaries](docs/native-boundaries.md).
* **Native Resource Ownership:** Explicit native representation/destructor metadata is validated across imports. Owners support moves, replacement assignment, borrows, consuming parameters, factory returns, safe null checks, and automatic scope cleanup; native adoption remains unsafe. See [resource contracts and boundaries](docs/native-resource-contracts.md).
* **Local Resource Structs:** Local struct literals may move named native resource owners into direct or nested fields. Cleanup runs recursively in reverse field order; resource fields reachable through local struct fields can be replaced from named owners. Copying, calls, and returns remain unsupported. See [resource struct contracts](docs/resource-structs.md).
* **Local Resource Arrays:** Fixed local arrays of native resources or resource-containing structs accept direct literals or empty initialization and clean up in reverse index order. Array copying and element extraction remain unsupported; see [resource array contracts](docs/resource-arrays.md).
* **Bounded C++ Interop:** `extern cpp` blocks bind declared free functions, overloads, explicit template instances, and class handles (constructor, destructor, member functions) through generated `extern "C"` adapters. Exceptions abort by default (or, with `catch`, report a recoverable failure) instead of unwinding into C; C-only projects need no C++ toolchain. Extern blocks may declare project `.c`/`.cpp` sources (`source "x.cpp";`) that are compiled and linked automatically. See [C++ interop](docs/cpp-interop.md).
* **Owned Byte Files:** Bounded ASCII paths support creation and existing read-only input. Borrowed byte/block I/O, mode checks, positioning and consuming close expose explicit outcomes; see [byte files](docs/byte-files.md).
* **Tree-Shaking Code Gen:** Smart header management that only includes necessary C headers (`stdio.h`, `stdint.h`, etc.) based on actual code usage.
* **Modern Type System:** Explicit fixed-width types (`i32`, `f64`, `str`, `b8`) with support for **Constants** (`const`) and **Explicit Casting** (`as`).
* **Aggregate Contracts:** Struct fields and fixed-array initializer elements are checked recursively before C generation; see [aggregate initialization](docs/aggregate-contracts.md).
* **Checked Fixed Arrays:** Invalid literal indices fail at compile time; other out-of-bounds accesses terminate with an error before accessing the element. See [array bounds](docs/array-bounds.md).
* **Value Copies:** Fixed-array bindings, assignments, and Sage parameters copy supported values into independent storage. Copyability is inferred from struct/array composition; see [value-copy semantics](docs/value-copy.md).
* **Modularity:** First-class support for `module` blocks and namespaced calls (`math::sum`). Callables are visible only through direct `use` imports, and C symbol collisions are rejected; see [callable resolution](docs/modules.md).
* **Extension Methods:** Module functions declared `method func` can be called as `value.func(args)`, resolved statically with ambiguity detection and the receiver contract (`T`, `&T`, `&mut T`) of the first parameter; see [extension methods](docs/extension-methods.md).
* **Developer Tooling:** Standardized **JSON** debug outputs for Tokens (`.tok.json`) and Abstract Syntax Trees (`.ast.json`).


## Dependencies

Sage acts as a transpiler (Source-to-Source), converting your `.sg` code into optimized C. To finalize the build into a native executable, it relies on an external C toolchain.

* **GCC (GNU Compiler Collection):** Required

### Linux (Debian/Ubuntu) Installation

On Debian-based systems, the easiest way to get everything you need is by installing the `build-essential` package.

1. Open your terminal.
2. Run:

```bash
sudo apt update && sudo apt install build-essential
```

3. Verify installation:

```bash
gcc --version
```

# Windows Installation (w64devkit — Recommended)

For Windows, we recommend using **w64devkit**, a portable and lightweight MinGW-w64 GCC toolchain that works directly in CMD, PowerShell, and VS Code — without MSYS2.

## 1. Download w64devkit

1. Go to:
   [https://www.mingw-w64.org/](https://www.mingw-w64.org/)

2. Navigate to:
   **Downloads → Pre-Built Toolchains**

3. Select:
   **w64devkit**

4. You will be redirected to:
   [https://github.com/skeeto/w64devkit](https://github.com/skeeto/w64devkit)

5. Open the **Releases** page.

6. Download the latest file named similar to:

```
w64devkit-<version>.zip
```

(Example: `w64devkit-1.20.0.zip`)

## 2. Extract the Toolchain

Extract the `.zip` file to a permanent location, for example:

```
C:\Program Files\w64devkit
```

After extraction, you should have:

```
C:\Program Files\w64devkit\bin\gcc.exe
```

## 3. Add GCC to the Windows PATH

To use `gcc` from CMD, PowerShell, or VS Code:

1. Press `Win + S`
2. Search for **Edit the system environment variables**
3. Click **Environment Variables**
4. Under **System variables**, select **Path**
5. Click **Edit**
6. Click **New**
7. Add:

```
C:\Program Files\w64devkit\bin
```

8. Click **OK** on all dialogs
9. Close and reopen your terminal

## 4. Verify Installation

Open a new **Command Prompt (CMD)** and run:

```cmd
gcc --version
```

If correctly installed, GCC version information will be displayed.

If you see:

```
'gcc' is not recognized as an internal or external command
```

Then:

* The PATH was not added correctly
* The terminal was not restarted
* The folder path is incorrect

## Why w64devkit?

* No MSYS2 required
* No special shell required
* Works directly in CMD and PowerShell
* Simple and lightweight
* Ideal for Sage’s C transpilation workflow

This setup allows Sage to generate C code and compile it immediately using:

```cmd
gcc output.c -o program.exe
```

Sage acts as a transpiler (Source-to-Source), converting your `.sg` code into optimized C. To finalize the build into a native executable, it relies on an external C toolchain.

* **GCC (GNU Compiler Collection):** [Official Website]() — **Required**

### Linux (Debian/Ubuntu) Installation

On Debian-based systems, the easiest way to get everything you need is by installing the `build-essential` package.

1. Open your terminal.
2. Run the following command:
```bash
sudo apt update && sudo apt install build-essential
```

3. Verify the installation by typing `gcc --version`.

### Windows (MinGW-w64) Installation

For Windows, we recommend using **MinGW-w64** via MSYS2 for a modern and stable environment.

#### 1. Install MSYS2

* Download and run the installer from [msys2.org]().
* Once finished, open the **MSYS2 UCRT64** terminal and run:
```bash
pacman -S mingw-w64-ucrt-x86_64-gcc
```

#### 2. Adding to System PATH

To run `gcc` from any terminal (PowerShell, CMD, or VS Code), you must add it to your Environment Variables:

1. Press `Win + S` and search for **"Edit the system environment variables"**.
2. Click **Environment Variables** (bottom right).
3. Under **System variables**, find the **Path** variable and click **Edit**.
4. Click **New** and paste the path to your MinGW bin folder (usually `C:\msys64\ucrt64\bin`).
5. Click **OK** on all windows.
6. **Restart your terminal** and type `gcc --version` to confirm.

## Compiler Pipeline

1. **Lexer:** Converts source code into a sequence of strictly typed `Tokens`.
2. **Parser:** Builds a hierarchical **Abstract Syntax Tree (AST)** using recursive descent.
3. **Semantic Analyzer:** Manages scopes via `SymbolTable`, validates mutability (`const`), and performs strict **Type Checking**.
4. **Code Generator:** Traverses the AST to emit optimized C11 code, handling ABI compliance and C-style type mapping.
5. **Native Toolchain:** Invokes GCC to compile the intermediate C code into a final binary.

## Syntax Example

```rust
use console;
use text;

struct Person
{
    name: str;
    age: i32;
    height: f32;
    money: f64;
    female: b8;
}

func main(): none
{
    const max: i32 = 5;

    // Loop + conditionals
    for (var i: i32 = 0; i < max; i++)
    {
        if (i % 2 == 0)
        {
            var line1: Text = $"Even: {i}";
            line1.print_line();
        }
        else
        {
            var line2: Text = $"Odd: {i}";
            line2.print_line();
        }
    }

    console::print_line("===");

    // Struct + formatted interpolation
    var person: Person = {
        name = "Alice",
        age = 30,
        height = 1.68,
        money = 1528.64,
        female = true
    };

    var line3: Text = $"Hi, I'm {person.name}.";
    line3.print_line();

    if (person.female)
    {
        var line4: Text = $"I am female, {person.age} years old.";
        line4.print_line();
    }
    else
    {
        var line5: Text = $"I am male, {person.age} years old.";
        line5.print_line();
    }

    var line6: Text = $"Height: {person.height:2f}m";
    line6.print_line();
    var line7: Text = $"Balance: ${person.money:2f}";
    line7.print_line();
}
```

## Current memory model, `new` and FFI

Sage currently restricts raw pointers (`T*`, including `none*`) in
ordinary code — declaring, casting to, or dereferencing one is a compile error. They are only
allowed inside an `unsafe { }` block or in an `unsafe func`. FFI declarations (`extern`) are
implicitly unsafe, since they cross into C. Safe code uses plain values that are
copied, [moved, borrowed, and cleaned up automatically](docs/memory.md); native
aliases created inside `unsafe` remain the programmer's responsibility.

### Plain values instead of `new` / `delete`

```rust
use text;

struct Person { name: str; age: i32; }

func main(): none
{
    // A plain struct value: no manual allocation or release.
    var hero: Person = { name = "Zelda", age = 118 };
    var line8: Text = $"{hero.name} is {hero.age}";
    line8.print_line();
}
```

Since v0.32.2, `new` and `delete` are manual memory management and are rejected
outside `unsafe` (S133). Inside `unsafe` they remain a checked trusted boundary
(moves, double deletion, and scope cleanup are still verified).

### Raw pointers require `unsafe`

```rust
unsafe
{
    var raw: none* = memory::alloc(400);
    var ptr: i32* = raw;
    ptr[0] = 42;
    memory::release(raw);
}
```

### Ergonomic FFI: interop aliases + opaque types

C interop aliases (`c_int`, `c_uint`, `c_char`, `c_size_t`, `c_void`, …) map onto the *native*
C types so bindings line up with real headers. Opaque C types are declared with `type Name;` and
referenced through pointers without needing their layout:

```rust
module file
{
    extern libc_stdio("stdio.h")
    {
        type FILE; // opaque handle provided by <stdio.h>
        func fopen(path: c_char*, mode: c_char*): FILE*;
        func fputs(text: c_char*, stream: FILE*): c_int;
        func fclose(stream: FILE*): c_int;
    }

    unsafe func open(path: str, mode: str): FILE* { return libc_stdio::fopen(path, mode); }
}
```

### Sage → C type mapping (quick reference)

| Sage            | C                | Notes                                  |
|-----------------|------------------|----------------------------------------|
| `i8..i64`/`u8..u64` | `int8_t..uint64_t` | Fixed-width primitives              |
| `f32` / `f64`   | `float` / `double` |                                        |
| `b8`            | `bool`           |                                        |
| `str`           | `char*`          | String surface type; lifetime is not checked |
| `none`          | `void`           |                                        |
| `none*`         | `void*`          | Raw pointer — `unsafe` only            |
| `c_int`, `c_uint`, `c_char`, `c_size_t`, `c_void`, … | `int`, `unsigned int`, `char`, `size_t`, `void`, … | FFI interop aliases (native width) |
| `type Name;`    | `Name`           | Opaque C type (from an extern header)  |

## Standard Library

The bundled standard library (`Sandbox/std/`) doubles as the reference for idiomatic Sage:

| Module    | Purpose                                                                 |
|-----------|-------------------------------------------------------------------------|
| `console` | Terminal I/O (`print`, `print_line`, `read`, `run`).                    |
| `memory`  | Raw heap primitives (`alloc`/`release`, `unsafe`). Prefer plain values, `text`, `int_vector`. |
| `file`    | Legacy raw `FILE*` I/O (`unsafe`). Deprecated: use `byte_file` with `Text` paths. |
| `byte_file` | Owned binary byte/block/Text I/O, bounded ASCII byte or `Text` paths, read-only input, explicit outcomes and consuming close. |
| `byte_buffer` | Owned fixed-capacity byte storage, checked initialized-prefix access and consuming release. |
| `text`    | Owned fixed-capacity text: append, compare, print and bounded line input without `unsafe`. |
| `int_vector` | Owned growable `i32` vector with a fixed limit, checked access and explicit growth outcomes. |
| `http_client` | Safe `get`/`post`/`download` over `Text`: curl started without a shell, bounded responses. Legacy `str` helpers stay `unsafe`. |
| `http_server` | Owned `HttpListener` (Winsock, links `ws2_32`): bounded `accept`, `respond`, automatic socket cleanup. |
| `test`    | Unit-testing assertions that emit `[PASS]`/`[FAIL]` lines.              |

The `std` directory contains only `.sg` files. Native support ships with the
compiler in `Runtime/include`. Since v0.19.0, import `http_client` and
`http_server` instead of `http` and `server`; see [the migration notes](docs/std-layout.md).

The [owned byte buffer](docs/byte-buffers.md) supports safe creation, shared reads,
exclusive mutation, and automatic cleanup without exposing native storage.
[Strings](docs/strings.md) explains literals and `$"..."` interpolation. [Owned text](docs/text.md) adds safe strings and bounded `read_line`, [`int_vector`](docs/int-vector.md)
a bounded growable collection; the
[std migration audit](docs/std-migration.md) tracks the remaining unsafe APIs. Safe HTTP is described in [HTTP](docs/http.md).

Direct native calls and legacy unbounded input helpers require an explicit
`unsafe` context; see [migration and remaining contracts](docs/native-boundaries.md).

Native builds are incremental: each generated C module is compiled to its own
object in `obj/` and reused while its generated C, included headers, compiler
version, flags and toolchain are unchanged. `sage build --clean` (also `run`
or an explicit file) forces a full rebuild; see [incremental builds](docs/incremental-build.md).

## Testing

Execution commands propagate the native application's exit status; see
[CLI exit status](docs/cli-exit-status.md) for build-only and failure behavior.

Tests are ordinary Sage programs (`Sandbox/tests/*.test.sg`) that use the `test` module:

```rust
use test;

func main(): none
{
    test::assert_eq_i32("add", 2 + 3, 5);
    test::assert_true("truth", 1 < 2);
}
```

The VS Code extension surfaces these in the **Testing** view (each assertion is a result), or run a
file directly with `sage <file>.test.sg` and read the `[PASS]`/`[FAIL]` output.

## Project Status

The project is currently in **v1.1.0-rc.1 (Release Candidate)**. See the
[changelog](CHANGELOG.md), [release notes](docs/release-notes-1.1.0.md), and
[known limitations](docs/known-limitations.md). Run the whole regression suite with
`tests/run-all.ps1 -CompilerDll <Sage.dll>`.

Integer literals are range-checked against fixed-width destinations, comparisons require compatible
operands, constant integer division by zero and by-value recursive structs are rejected, and signed
overflow wraps (`-fwrapv`); see [arithmetic](docs/arithmetic.md). Loop conditions count as repeated
paths for ownership (S145).

`sage check [file.sg]` validates a program (analysis and C generation) without invoking GCC, and
`sage --help` lists every command; see the [CLI reference](docs/cli.md). Unexpected compiler
exceptions are reported as `S901` (a compiler bug), distinct from tool failures (`S900`).

Builds compile each generated module, declared native source, and C++ adapter into its own
object and reuse unchanged objects from a content-addressed cache; `--clean` forces a full
rebuild. See [incremental builds](docs/incremental-build.md).

Diagnostics are available as structured JSON with `--diagnostics json`; see
[diagnostics](docs/diagnostics.md) for the stable code table and the JSON fields.

`sage graphify build` persists a deterministic, incremental, compiler-derived semantic index
under `obj/graphify`, and `sage graphify query symbol|refs|callers|callees|deps|contract|module <name>`
answers focused JSON questions about it; see [Graphify](docs/graphify.md).

Phase 4 migrates the standard library to owned, safe APIs: `text`, `int_vector`,
`Text` file paths, shell-free HTTP, and an owned HTTP listener. The Sandbox app and
examples use no `unsafe`. See the [std migration audit](docs/std-migration.md).

Phase 5 resolves callables only through direct `use` imports and rejects
callables whose generated C symbols would collide (S212); see [modules](docs/modules.md).
Opt-in `method func` declarations add statically resolved extension methods
(`value.read()` for `counter::read(&value)`); see [extension methods](docs/extension-methods.md).

Safe Sage has no manual memory management: `new`/`delete` and raw pointers are
unsafe-only, structs owning native resources move by value with exactly-once
cleanup, and borrows cannot escape their owner. See
[guarantees and limits](docs/memory.md#guarantees-and-limits-v0322).

Phase 2 also supports local fixed arrays of same-file structs containing native
resources. Literal elements move named owners into fields; generated cleanup
releases elements in reverse index order and fields in reverse declaration
order. See [resource arrays](docs/resource-arrays.md) for the supported subset.
Resource fields of local structs also support standalone replacement from a
named owner, including nested struct field paths. The old field is released
before scope cleanup.

Phase 3 native interoperability adds opt-in recoverable C++ exceptions (`catch`), S212 detection of
colliding native symbols, and an FFI safety review in [native boundaries](docs/native-boundaries.md).
Header parsing with Clang is deferred; see [C++ interop](docs/cpp-interop.md).

* [x] **CLI & Project System** (`new`, `build`, `run`, `--version`)
* [x] **Variable Declarations** (`var`) & **Constants** (`const`)
* [x] **Control Flow** (`if`, `else`, `while`, `for`)
* [x] **FFI / External Functions** (`extern`)
* [x] **Header Tree-Shaking** (Normalized & Optimized C output)
* [x] **Logical & Comparison Operators** (`&&`, `||`, `!`, `==`, etc.)
* [x] **Modules & Namespaces** (`::`)
* [x] **String Interpolation** (`$"Hello {name}"` builds an owned `Text`; no shared buffers, see [strings](docs/strings.md))
* [x] **Native Compilation** (GCC Integration)
* [x] **Structs and Custom Types**
* [x] **Arrays and Pointers**
* [x] **Memory Safety** (`unsafe` blocks gate raw pointers; `const` enforced)
* [x] **Ownership & Borrowing** (moves, `&T`/`&mut T`, automatic cleanup; `new`/`delete` only in `unsafe`)
* [x] **Ergonomic FFI** (`c_*` interop aliases + opaque `type` declarations)
* [x] **Bounded C++ Interop** (`extern cpp` adapters for declared functions and class handles)
* [x] **Modular Standard Library** (Libc decoupled from Compiler Core)
* [x] **Visitor-based Transpilation** (Full separation of Header/Logic)

## License

This project is licensed under the **Apache License 2.0**.

### Why Apache 2.0?
Sage is built for the community. This license allows you to:
* **Use for any purpose:** Commercial or private.
* **Modify and Distribute:** You can fork and change the code.
* **Attribution:** You must keep the original copyright notice and credit Kellvyn Sampaio.

© 2026 Kellvyn Sampaio — Sage Language Project
