param([Parameter(Mandatory = $true)][string]$CompilerDll)

# Regression cases for rules that previously let invalid programs reach C (v1.1.0 audit):
# loop-condition moves (S145), integer literal ranges (S113), comparison typing (S114),
# constant integer division by zero (S115) and by-value recursive structs (S116).
# Each case runs 'sage check', which analyzes and generates C without the native toolchain.
$ErrorActionPreference = 'Stop'
$compilerPath = (Resolve-Path -LiteralPath $CompilerDll).Path
$probeDir = Join-Path ([IO.Path]::GetTempPath()) ("sage-soundness-" + [guid]::NewGuid().ToString('N'))
$sourceDir = Join-Path $probeDir 'src'
New-Item -ItemType Directory -Path $sourceDir | Out-Null

$resource = 'extern native("stdio.h") { type FILE; func fclose(value: FILE*): c_int; resource OwnedFile: FILE* drop fclose; } ' +
    'func take(f: OwnedFile): b8 { return true; } ' +
    'unsafe func make(): OwnedFile { var r: OwnedFile = (0 as FILE*) as OwnedFile; return r; } '
$cases = @(
    @{ Name = 'while_condition_moves_outer_owner'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); while (take(f)) {} }'; Error = 'S145' },
    @{ Name = 'for_condition_moves_outer_owner'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); for (var i: i32 = 0; take(f); i++) {} }'; Error = 'S145' },
    @{ Name = 'for_initializer_moves_once'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); for (var done: b8 = take(f); !done; done = true) {} }' },
    @{ Name = 'loop_condition_reads_scalar'; Code = 'func main(): none { var i: i32 = 0; while (i < 3) { i++; } }' },

    @{ Name = 'i8_literal_overflow'; Code = 'func main(): none { var x: i8 = 300; }'; Error = 'S113' },
    @{ Name = 'u8_literal_bounds'; Code = 'func main(): none { var x: u8 = 255; var y: u8 = 0; }' },
    @{ Name = 'u8_literal_overflow'; Code = 'func main(): none { var x: u8 = 256; }'; Error = 'S113' },
    @{ Name = 'i32_literal_overflow'; Code = 'func main(): none { var x: i32 = 2147483648; }'; Error = 'S113' },
    @{ Name = 'i64_wide_literal'; Code = 'func main(): none { var x: i64 = 5000000000; }' },
    @{ Name = 'literal_argument_overflow'; Code = 'func f(v: i16): none {} func main(): none { f(40000); }'; Error = 'S113' },
    @{ Name = 'literal_return_overflow'; Code = 'func f(): u16 { return 70000; } func main(): none {}'; Error = 'S113' },
    @{ Name = 'literal_field_overflow'; Code = 'struct P { x: i8; } func main(): none { var p: P = { x = 128 }; }'; Error = 'S113' },

    @{ Name = 'compare_structs'; Code = 'struct P { x: i32; } func main(): none { var a: P = { x = 1 }; var b: P = { x = 1 }; var c: b8 = a == b; }'; Error = 'S114' },
    @{ Name = 'compare_int_with_bool'; Code = 'func main(): none { var a: i32 = 1; var c: b8 = a == true; }'; Error = 'S114' },
    @{ Name = 'compare_str_with_int'; Code = 'func main(): none { var c: b8 = "x" < 3; }'; Error = 'S114' },
    @{ Name = 'compare_numeric_mix'; Code = 'func main(): none { var a: i64 = 1; var b: f32 = 2.0; var c: b8 = a < 3 && b > 1.0 && a != 0; }' },
    @{ Name = 'compare_bools'; Code = 'func main(): none { var a: b8 = true; var c: b8 = a == false; }' },
    @{ Name = 'compare_struct_fields'; Code = 'struct P { x: i32; } func main(): none { var a: P = { x = 1 }; var c: b8 = a.x == 1; }' },
    @{ Name = 'compare_borrowed_scalar'; Code = 'func f(v: &i32): b8 { return v > 0; } func main(): none {}' },
    @{ Name = 'compare_raw_pointers'; Code = 'unsafe func main(): none { var p: i32* = 0 as i32*; var q: none* = 0 as none*; var c: b8 = p == q; }' },

    @{ Name = 'divide_by_constant_zero'; Code = 'func main(): none { var x: i32 = 7; var y: i32 = x / 0; }'; Error = 'S115' },
    @{ Name = 'remainder_by_constant_zero'; Code = 'func main(): none { var x: i32 = 7; var y: i32 = x % 0; }'; Error = 'S115' },
    @{ Name = 'divide_by_variable'; Code = 'func main(): none { var x: i32 = 7; var d: i32 = 0; var y: i32 = x / d; }' },
    @{ Name = 'float_divide_by_zero'; Code = 'func main(): none { var x: f64 = 1.0 / 0; }' },

    @{ Name = 'self_recursive_struct'; Code = 'struct P { next: P; } func main(): none {}'; Error = 'S116' },
    @{ Name = 'array_recursive_struct'; Code = 'struct P { items: P[2]; } func main(): none {}'; Error = 'S116' },
    @{ Name = 'mutually_recursive_structs'; Code = 'struct A { b: B; } struct B { a: A; } func main(): none {}'; Error = 'S116' },
    @{ Name = 'nested_struct'; Code = 'struct A { x: i32; } struct B { a: A; items: A[2]; } func main(): none {}' },
    @{ Name = 'pointer_indirection_struct'; Code = 'unsafe func main(): none {} struct Node { value: i32; }' }

    @{ Name = 'conditional_condition_type'; Code = 'func main(): none { var x: i32 = 1 ? 2 : 3; }'; Error = 'S104' },
    @{ Name = 'conditional_branch_types'; Code = 'func main(): none { var x: i32 = true ? 1 : false; }'; Error = 'S117' },
    @{ Name = 'conditional_missing_colon'; Code = 'func main(): none { var x: i32 = true ? 1; }'; Error = 'S001' },
    @{ Name = 'conditional_array'; Code = 'func main(): none { var a: i32[2] = {1, 2}; var b: i32[2] = true ? a : a; }'; Error = 'S117' },
    @{ Name = 'conditional_resource'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); true ? f : f; }'; Error = 'S191' },
    @{ Name = 'conditional_consumes_once'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); var used: b8 = true ? take(f) : take(f); }' },
    @{ Name = 'conditional_maybe_consumes'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); var used: b8 = true ? take(f) : false; take(f); }'; Error = 'S142' },
    @{ Name = 'logical_maybe_consumes'; Code = $resource + 'unsafe func main(): none { var f: OwnedFile = make(); var used: b8 = false && take(f); take(f); }'; Error = 'S142' }
)

try {
    $mainPath = Join-Path $sourceDir 'main.sg'
    foreach ($case in $cases) {
        Set-Content -LiteralPath $mainPath -Value $case.Code
        $ErrorActionPreference = 'Continue'
        $text = (& dotnet $compilerPath check $mainPath 2>&1 | ForEach-Object { "$_" }) -join "`n"
        $exitCode = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        if ($case.Error) {
            if ($exitCode -eq 0 -or $text -notmatch ("error " + $case.Error + ':')) {
                throw "$($case.Name): expected $($case.Error), got status $exitCode.`n$text"
            }
        }
        elseif ($exitCode -ne 0 -or $text -notmatch 'Check passed') {
            throw "$($case.Name): expected a successful check.`n$text"
        }
    }

    # Accepted programs still build and run: the fixed rules do not change generated code.
    Set-Content -LiteralPath $mainPath -Value 'func main(): none { var x: u8 = 255; var big: i64 = 5000000000; var c: b8 = x == 255 && big > 0; }'
    $ErrorActionPreference = 'Continue'
    $text = (& dotnet $compilerPath $mainPath 2>&1 | ForEach-Object { "$_" }) -join "`n"
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0) { throw "Accepted program must build and run.`n$text" }

    Write-Output "Language soundness checks passed: $($cases.Count) cases."
}
finally {
    Remove-Item -LiteralPath $probeDir -Recurse -Force
}
