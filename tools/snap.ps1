param(
    [switch]$Update,
    [double]$Threshold = 0.004
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$screenshots = Join-Path $root "artifacts/screenshots"
$baselines = Join-Path $root "tests/Assets/snapshots"

$dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnet = if ($dotnetCommand) { $dotnetCommand.Source } else { Join-Path $env:USERPROFILE ".dotnet/dotnet.exe" }
$sdks = if (Test-Path $dotnet) { & $dotnet --list-sdks 2>$null } else { @() }
if (-not $sdks) {
    $local = Join-Path $env:USERPROFILE ".dotnet/dotnet.exe"
    if (Test-Path $local) { $dotnet = $local }
}
if (-not (Test-Path $dotnet)) {
    throw "dotnet SDK not found."
}

Push-Location $root
try {
    & $dotnet test tests/AirMarkdown.App.Tests/AirMarkdown.App.Tests.csproj -c Release --nologo --filter "FullyQualifiedName~MainWindowRenderTests"
    if ($LASTEXITCODE -ne 0) {
        throw "Render tests failed."
    }
}
finally {
    Pop-Location
}

Add-Type -AssemblyName System.Drawing
$files = Get-ChildItem $screenshots -Filter *.png | Sort-Object Name
if ($files.Count -eq 0) {
    throw "No screenshots were produced in $screenshots."
}

if ($Update) {
    New-Item -ItemType Directory -Force -Path $baselines | Out-Null
    foreach ($file in $files) {
        Copy-Item $file.FullName (Join-Path $baselines $file.Name) -Force
    }
    Write-Host "Updated $($files.Count) baselines in $baselines."
    exit 0
}

if (-not (Test-Path $baselines)) {
    Write-Host "No baselines yet. Run: pwsh tools/snap.ps1 -Update"
    exit 0
}

$failed = 0
foreach ($file in $files) {
    $baseline = Join-Path $baselines $file.Name
    if (-not (Test-Path $baseline)) {
        Write-Host "NEW     $($file.Name) (no baseline)"
        $failed++
        continue
    }

    $current = [System.Drawing.Bitmap]::FromFile($file.FullName)
    $expected = [System.Drawing.Bitmap]::FromFile($baseline)
    try {
        if ($current.Width -ne $expected.Width -or $current.Height -ne $expected.Height) {
            Write-Host "SIZE    $($file.Name): $($current.Width)x$($current.Height) vs $($expected.Width)x$($expected.Height)"
            $failed++
            continue
        }

        $different = 0
        $total = $current.Width * $current.Height
        for ($y = 0; $y -lt $current.Height; $y += 2) {
            for ($x = 0; $x -lt $current.Width; $x += 2) {
                $a = $current.GetPixel($x, $y)
                $b = $expected.GetPixel($x, $y)
                $delta = [Math]::Abs($a.R - $b.R) + [Math]::Abs($a.G - $b.G) + [Math]::Abs($a.B - $b.B)
                if ($delta -gt 24) { $different++ }
            }
        }

        $sampled = [Math]::Ceiling($total / 4)
        $ratio = if ($sampled -eq 0) { 0 } else { $different / $sampled }
        if ($ratio -gt $Threshold) {
            Write-Host ("DIFF    {0}: {1:P2} pixels differ" -f $file.Name, $ratio)
            $failed++
        }
        else {
            Write-Host ("OK      {0}: {1:P2} pixels differ" -f $file.Name, $ratio)
        }
    }
    finally {
        $current.Dispose()
        $expected.Dispose()
    }
}

if ($failed -gt 0) {
    Write-Host "$failed snapshot(s) differ. Review artifacts/screenshots, then run -Update if the change is intended."
    exit 1
}
Write-Host "All snapshots match."
