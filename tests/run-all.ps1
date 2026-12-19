param(
    [Parameter(Mandatory = $true)]
    [string]$CompilerDll,
    # Optional name filter applied to both script and Sandbox test file names.
    [string]$Filter = '*'
)

# Runs the whole regression suite against one compiler build: every tests/*.ps1 script
# (except this runner) and every Sandbox/tests/*.test.sg program. A script passes when it
# exits normally; a Sandbox program passes when it prints no [FAIL] marker and exits zero.
# Prints one line per item and a summary, and exits 1 when anything failed.
$ErrorActionPreference = 'Stop'
$compilerPath = (Resolve-Path -LiteralPath $CompilerDll).Path
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$failures = New-Object System.Collections.Generic.List[string]
$scriptCount = 0
$programCount = 0
$passMarkers = 0

$scripts = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.ps1' |
    Where-Object { $_.Name -ne 'run-all.ps1' -and $_.BaseName -like $Filter } |
    Sort-Object Name
foreach ($script in $scripts) {
    $scriptCount++
    # Windows PowerShell turns a child's stderr into error records; judge only by the exit code.
    $ErrorActionPreference = 'Continue'
    $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $script.FullName -CompilerDll $compilerPath 2>&1 |
        ForEach-Object { "$_" }
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -eq 0) {
        Write-Output "[OK]   $($script.Name)"
    }
    else {
        $failures.Add($script.Name)
        Write-Output "[FAIL] $($script.Name)"
        $output | Select-Object -Last 15 | ForEach-Object { Write-Output "       $_" }
    }
}

$programs = Get-ChildItem -LiteralPath (Join-Path $repoRoot 'Sandbox/tests') -Filter '*.test.sg' |
    Where-Object { $_.Name -like "$Filter*" } |
    Sort-Object Name
Push-Location (Join-Path $repoRoot 'Sandbox')
try {
    foreach ($program in $programs) {
        $programCount++
        $ErrorActionPreference = 'Continue'
        $output = (& dotnet $compilerPath $program.FullName 2>&1 | ForEach-Object { "$_" }) -join "`n"
        $exit = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        $passes = ([regex]::Matches($output, '\[PASS\]')).Count
        $fails = ([regex]::Matches($output, '\[FAIL\]')).Count
        $passMarkers += $passes
        if ($exit -eq 0 -and $fails -eq 0 -and $passes -gt 0) {
            Write-Output "[OK]   $($program.Name) ($passes passed)"
        }
        else {
            $failures.Add($program.Name)
            Write-Output "[FAIL] $($program.Name) (exit $exit, $fails failed, $passes passed)"
            $output -split "`n" | Where-Object { $_ -notmatch '\[PASS\]' } |
                Select-Object -Last 15 | ForEach-Object { Write-Output "       $_" }
        }
    }
}
finally { Pop-Location }

Write-Output ''
Write-Output "Scripts: $scriptCount, Sandbox programs: $programCount, [PASS] markers: $passMarkers, failures: $($failures.Count)"
if ($failures.Count -gt 0) {
    Write-Output "Failed: $($failures -join ', ')"
    exit 1
}
exit 0
