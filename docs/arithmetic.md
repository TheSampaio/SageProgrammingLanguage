# Arithmetic, literals and comparisons (v0.41.0)

## Problem

Several numeric programs used to pass analysis and then truncate, compare by C representation, or
reach undefined behavior in the generated C (`var x: i8 = 300;`, `a == b` on structs, `x / 0`).
This page specifies the checked subset.

## Rules

| Rule | Code | Valid | Invalid |
| --- | --- | --- | --- |
| An integer literal that initializes, is assigned to, passed as, returned as, or stored in a field or element of a fixed-width integer type must fit that type. | S113 | `var x: u8 = 255;` `var y: i64 = 5000000000;` | `var x: i8 = 300;` `f(40000)` for an `i16` parameter |
| A comparison (`==` `!=` `<` `<=` `>` `>=`) takes two numeric values (Sage or C interop scalars, borrows of them included), or two values of the same `b8`, `str`, C interop or raw pointer type (`none*` compares with any pointer). | S114 | `a.x == 1`, `flag == false`, `p == q` | `a == b` on structs or arrays, `n == true`, `"x" < 3` |
| Integer `/` and `%` by a constant zero (`0` or `-0`) are rejected. Floating-point division keeps IEEE semantics. | S115 | `x / d`, `1.0 / 0` | `x / 0`, `x % 0` |

Mixed numeric operands promote to the later type of `i8 u8 i16 u16 i32 u32 i64 u64 f32 f64`
(for example `i32 + u32` is `u32`, `i64 + f32` is `f32`), exactly as before; other arithmetic
operands are rejected (S108). `as` casts use C conversion semantics.

## Conditional expressions

`condition ? whenTrue : whenFalse` evaluates the `b8` condition once, then evaluates and returns
the value of the selected branch. Both branches are checked at compile time.

```sage
var label: str = score >= 60 ? "pass" : "retry";
var grade: i32 = score >= 90 ? 3 : score >= 60 ? 2 : 1;
```

The operator binds more loosely than `||` and more tightly than assignment. Nested conditionals
associate to the right. Branch types must match or promote through the numeric hierarchy above.
An array, an owning reference, a native resource, or a value that contains native resources cannot
be selected directly. Calls that consume resources can return ordinary values, and an owner that
may have been consumed by either branch cannot be used after the expression.

Inside an interpolated string, a colon after the complete conditional starts the optional format,
as in `$"{ready ? 7 : 0:03d}"`.

## Runtime behavior

- Signed and unsigned integer overflow wraps modulo 2^N. Generated C is compiled with `-fwrapv`, so
  signed overflow is defined two's-complement wrapping instead of C undefined behavior. Overflow is
  not reported.
- Not checked at run time (C semantics, possibly undefined): a zero divisor that is not a constant,
  `INT_MIN / -1`, and `as` conversions of out-of-range floating-point values to integers. Sage has
  no shift or bitwise operators.

## Compatibility

S113-S115 reject programs that previous versions accepted. Each rejected program either truncated a
constant, failed later in GCC (struct comparisons), or had undefined behavior, so no valid program
changes meaning. `-fwrapv` enters the native build cache key, so the first build after upgrading
recompiles every object.

## Validation

`tests/language-soundness.ps1` holds valid and invalid cases for each rule and builds and runs an
accepted program.
