param(
    [Parameter(Mandatory = $true)]
    [string]$CompilerDll
)

$ErrorActionPreference = 'Stop'
$compilerPath = (Resolve-Path -LiteralPath $CompilerDll).Path
$probeDir = Join-Path ([IO.Path]::GetTempPath()) ("sage-cli-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $probeDir | Out-Null

try {
    $versionOutput = & dotnet $compilerPath --version 2>&1
    if ($LASTEXITCODE -ne 0 -or ($versionOutput -join "`n") -notmatch 'Sage Compiler v\d+\.\d+\.\d+') {
        throw "--version should succeed and report a semantic version."
    }

    foreach ($flag in @('--help', '-h', 'help')) {
        $helpOutput = (& dotnet $compilerPath $flag 2>&1) -join "`n"
        if ($LASTEXITCODE -ne 0 -or $helpOutput -notmatch 'Usage:' -or $helpOutput -notmatch 'sage check') {
            throw "$flag should succeed and print usage including 'check'."
        }
    }

    $source = Join-Path $probeDir 'invalid.sg'
    Set-Content -LiteralPath $source -Value 'use absent_probe_module; func main(): none {}'
    $diagnostic = & dotnet $compilerPath $source 2>&1
    if ($LASTEXITCODE -eq 0 -or ($diagnostic -join "`n") -notmatch 'error S007:') {
        throw "An unresolved import should fail with S007 and a nonzero exit code."
    }

    $sourceDir = Join-Path $probeDir 'src'
    New-Item -ItemType Directory -Path $sourceDir | Out-Null
    $runtimeSource = Join-Path $sourceDir 'main.sg'
    Set-Content -LiteralPath $runtimeSource -Value 'extern native("stdlib.h") { func exit(code: c_int): none; } unsafe func main(): none { native::exit(37); }'
    $output = & dotnet $compilerPath $runtimeSource 2>&1
    if ($LASTEXITCODE -ne 37) {
        throw "Explicit-file execution must propagate native exit 37, received $LASTEXITCODE.`n$output"
    }
    Push-Location $probeDir
    try {
        $output = & dotnet $compilerPath build 2>&1
        if ($LASTEXITCODE -ne 0) { throw "Build-only must succeed without executing the application.`n$output" }
        $output = & dotnet $compilerPath run 2>&1
        if ($LASTEXITCODE -ne 37) { throw "Run must propagate native exit 37, received $LASTEXITCODE.`n$output" }
    }
    finally { Pop-Location }

    Set-Content -LiteralPath $runtimeSource -Value 'func main(): none {}'
    $output = & dotnet $compilerPath $runtimeSource 2>&1
    if ($LASTEXITCODE -ne 0) { throw "A successful application must return zero.`n$output" }

    # 'check' analyzes without linking or running: the exit-37 program is never executed.
    Set-Content -LiteralPath $runtimeSource -Value 'extern native("stdlib.h") { func exit(code: c_int): none; } unsafe func main(): none { native::exit(37); }'
    Remove-Item -LiteralPath (Join-Path $probeDir 'bin') -Recurse -Force -ErrorAction SilentlyContinue
    $output = (& dotnet $compilerPath check $runtimeSource 2>&1) -join "`n"
    if ($LASTEXITCODE -ne 0 -or $output -notmatch 'Check passed') { throw "check must succeed without running the program.`n$output" }
    if (Get-ChildItem -Path (Join-Path $probeDir 'bin') -Filter *.exe -ErrorAction SilentlyContinue) { throw 'check must not produce an executable.' }
    Push-Location $probeDir
    try {
        $output = (& dotnet $compilerPath check 2>&1) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "Project check (src/main.sg) must succeed.`n$output" }
        $output = (& dotnet $compilerPath check --diagnostics json 2>&1) -join "`n"
        if ($LASTEXITCODE -ne 0 -or $output.Trim().Length -ne 0) { throw "check in JSON mode must be silent on success.`n$output" }
    }
    finally { Pop-Location }
    Set-Content -LiteralPath $runtimeSource -Value 'func main(): none { missing(); }'
    $output = (& dotnet $compilerPath check $runtimeSource 2>&1) -join "`n"
    if ($LASTEXITCODE -ne 1 -or $output -notmatch 'error S105:') { throw "check must report diagnostics with status 1.`n$output" }

    Write-Output 'CLI exit-code checks passed.'
}
finally {
    Remove-Item -LiteralPath $probeDir -Recurse -Force
}
