param(
    [Parameter(Mandatory = $true)][string]$CompilerDll,
    [int]$Seed = 20261218,
    [int]$PerFile = 4
)

# Deterministic mutation fuzzing of the front end. Every Sandbox test and app source is mutated
# (truncation, deletion, fragment insertion, line duplication/removal) and checked with
# 'sage check --diagnostics json'. Invalid input must always yield a JSON language diagnostic:
# never an internal compiler error (S901), a tool failure (S900), non-JSON output, or a silent failure.
# Raise -PerFile for a longer local run; the default keeps the regression suite fast.
$ErrorActionPreference = 'Stop'
$compilerPath = (Resolve-Path -LiteralPath $CompilerDll).Path
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$probeDir = Join-Path ([IO.Path]::GetTempPath()) ("sage-robustness-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $probeDir 'src') | Out-Null
Copy-Item -LiteralPath (Join-Path $repoRoot 'Sandbox/std') -Destination (Join-Path $probeDir 'std') -Recurse

$random = [Random]::new($Seed)
$fragments = @('{', '}', '(', ')', ';', ',', '&', '&mut ', '*', '::', '.', '=', '$"', '"', 'unsafe ', 'return ',
    'var ', 'func ', 'struct ', 'new ', 'delete ', '[', ']', ' as ', '0', 'null', ':', 'method ', 'resource ',
    'extern ', '{x}', '$"{', 'while (true) ', 'if (', 'else ', '99999999999999999999', '/ 0')
$corpus = Get-ChildItem -Path (Join-Path $repoRoot 'Sandbox/tests'), (Join-Path $repoRoot 'Sandbox/src') -Filter *.sg | Sort-Object Name
$mainPath = Join-Path $probeDir 'src/main.sg'
$count = 0

function Get-Mutation([string]$Text) {
    $position = $random.Next([Math]::Max(1, $Text.Length))
    $lines = $Text -split "`n"
    switch ($random.Next(5)) {
        0 { return $Text.Substring(0, $position) }
        1 { return $Text.Remove($position, [Math]::Min($random.Next(1, 12), $Text.Length - $position)) }
        2 { return $Text.Insert($position, $fragments[$random.Next($fragments.Count)]) }
        3 { $line = $random.Next($lines.Count); return (@($lines[0..$line]) + @($lines[$line..($lines.Count - 1)])) -join "`n" }
        default { $line = $random.Next($lines.Count); return (@($lines | Select-Object -Index (0..($lines.Count - 1) | Where-Object { $_ -ne $line }))) -join "`n" }
    }
}

try {
    foreach ($file in $corpus) {
        $text = Get-Content -LiteralPath $file.FullName -Raw
        for ($index = 0; $index -lt $PerFile; $index++) {
            $mutation = Get-Mutation $text
            $count++
            [IO.File]::WriteAllText($mainPath, $mutation)
            $ErrorActionPreference = 'Continue'
            $lines = @(& dotnet $compilerPath check $mainPath --diagnostics json 2>&1 | ForEach-Object { "$_" } | Where-Object { $_.Trim() })
            $exitCode = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'
            $failure = $null
            foreach ($line in $lines) {
                try { $diagnostic = $line | ConvertFrom-Json } catch { $failure = "non-JSON output: $line"; break }
                if ($diagnostic.code -in @('S900', 'S901')) { $failure = "$($diagnostic.code): $($diagnostic.message)"; break }
            }
            if (-not $failure -and $exitCode -ne 0 -and $lines.Count -eq 0) { $failure = "exit $exitCode without a diagnostic" }
            if (-not $failure -and $exitCode -eq 0 -and $lines.Count -ne 0) { $failure = 'diagnostics printed on success' }
            if ($failure) {
                $saved = Join-Path ([IO.Path]::GetTempPath()) ("sage-robustness-case-$Seed-$count.sg")
                [IO.File]::WriteAllText($saved, $mutation)
                throw "$($file.Name) mutation $index`: $failure`nReproducer: $saved"
            }
        }
    }
    Write-Output "Front-end robustness checks passed: $count mutations (seed $Seed)."
}
finally {
    Remove-Item -LiteralPath $probeDir -Recurse -Force
}
