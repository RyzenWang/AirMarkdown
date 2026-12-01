param(
    [string]$Exe = "artifacts/publish/win-x64/AirMarkdown.exe",
    [string]$File = "",
    [ValidateSet("startup", "open", "render")]
    [string]$Mode = "startup",
    [int]$Runs = 5,
    [switch]$Keep
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$exePath = if ([System.IO.Path]::IsPathRooted($Exe)) { $Exe } else { Join-Path $root $Exe }
if (-not (Test-Path $exePath)) {
    throw "Benchmark executable not found: $exePath. Publish first (see docs/performance.md)."
}

if ($File -and -not (Test-Path (Join-Path $root $File)) -and -not (Test-Path $File)) {
    throw "Document not found: $File"
}
if ($File -and -not [System.IO.Path]::IsPathRooted($File)) {
    $File = Join-Path $root $File
}

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ("airmarkdown-bench-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $temp | Out-Null
$env:AIRMARKDOWN_SETTINGS_DIR = Join-Path $temp "settings"
$env:AIRMARKDOWN_DRAFTS_DIR = Join-Path $temp "drafts"
$env:AIRMARKDOWN_GPU_RENDER = "0"

$rows = @()
try {
    for ($i = 1; $i -le $Runs; $i++) {
        $outFile = Join-Path $temp "run-$i.out"
        $errFile = Join-Path $temp "run-$i.err"
        $arguments = "--bench=$Mode"
        if ($File) {
            $arguments += " `"$File`""
        }

        $process = Start-Process -FilePath $exePath -ArgumentList $arguments -Wait -PassThru -NoNewWindow `
            -RedirectStandardOutput $outFile -RedirectStandardError $errFile
        if ($process.ExitCode -ne 0) {
            $detail = if (Test-Path $outFile) { Get-Content $outFile -Raw } else { "" }
            throw "Run $i failed with exit code $($process.ExitCode). $detail"
        }

        $values = @{}
        Get-Content $outFile | ForEach-Object {
            if ($_ -match '^([a-zA-Z0-9_]+)=(.*)$') {
                $values[$matches[1]] = $matches[2]
            }
        }

        if ($values.ContainsKey("error")) {
            throw "Run $i reported error=$($values['error'])"
        }

        $rows += ,$values
    }
}
finally {
    if (-not $Keep) {
        Remove-Item -Recurse -Force $temp -ErrorAction SilentlyContinue
    }
    else {
        Write-Host "Raw output kept in $temp"
    }
}

function Get-Percentile([double[]]$Values, [double]$Percentile) {
    if ($Values.Count -eq 0) { return $null }
    $sorted = $Values | Sort-Object
    $index = [Math]::Ceiling(($Percentile / 100.0) * $sorted.Count) - 1
    return $sorted[[Math]::Max(0, [Math]::Min($index, $sorted.Count - 1))]
}

$metricNames = @()
foreach ($row in $rows) {
    foreach ($key in $row.Keys) {
        if ($key -notin $metricNames) { $metricNames += $key }
    }
}

Write-Host ""
Write-Host "AirMarkdown bench ($Mode, $Runs runs, $(Get-Date -Format 'yyyy-MM-dd HH:mm'))"
Write-Host "exe: $exePath"
if ($File) { Write-Host "file: $File" }
Write-Host ""
Write-Host "| metric | median | p95 | min | max |"
Write-Host "| --- | ---: | ---: | ---: | ---: |"

foreach ($metric in $metricNames) {
    $numbers = @()
    foreach ($row in $rows) {
        if ($row.ContainsKey($metric)) {
            $parsed = 0.0
            if ([double]::TryParse($row[$metric], [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$parsed)) {
                $numbers += $parsed
            }
        }
    }

    if ($numbers.Count -eq 0) { continue }
    $sorted = $numbers | Sort-Object
    $median = if ($sorted.Count % 2 -eq 1) {
        $sorted[[int][Math]::Floor($sorted.Count / 2)]
    }
    else {
        ($sorted[$sorted.Count / 2 - 1] + $sorted[$sorted.Count / 2]) / 2
    }
    $p95 = Get-Percentile $numbers 95
    $line = "| $metric | {0:0.0} | {1:0.0} | {2:0.0} | {3:0.0} |" -f $median, $p95, $sorted[0], $sorted[-1]
    Write-Host $line
}
