param(
    [string]$Version = "1.0.0.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$payload = Join-Path $root "artifacts/msix/payload"
$outDir = Join-Path $root "artifacts/msix"
$staging = Join-Path $root "artifacts/msix/staging"
$msix = Join-Path $outDir "AirMarkdown_${Version}_x64.msix"

if (-not (Test-Path (Join-Path $payload "AirMarkdown.exe"))) {
    throw "Payload missing. Run: dotnet publish ... -o artifacts/msix/payload"
}

$makeappx = Get-Command makeappx.exe -ErrorAction SilentlyContinue
if (-not $makeappx) {
    $candidate = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $candidate) { throw "makeappx.exe not found. Install the Windows SDK." }
    $makeappx = $candidate.FullName
}
else {
    $makeappx = $makeappx.Source
}

if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
New-Item -ItemType Directory -Force -Path $staging | Out-Null
Copy-Item "$payload/*" $staging -Recurse -Force
Copy-Item (Join-Path $root "packaging/msix/AppxManifest.xml") $staging -Force
Copy-Item (Join-Path $root "packaging/msix/Assets") $staging -Recurse -Force

$manifest = Join-Path $staging "AppxManifest.xml"
(Get-Content $manifest -Raw).Replace('Version="1.0.0.0"', "Version=`"$Version`"") |
    Set-Content $manifest -Encoding utf8

if (Test-Path $msix) { Remove-Item $msix -Force }
& $makeappx pack /d $staging /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }
Write-Host "Created $msix (unsigned)"
