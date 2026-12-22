param(
    [ValidateSet("win-x64", "win-arm64")]
    [string]$Rid = "win-x64",
    [string]$Output = "artifacts"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$propsPath = Join-Path $root "Directory.Build.props"
[xml]$props = Get-Content $propsPath
$version = @($props.Project.PropertyGroup.Version) | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "Version not found in $propsPath" }

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet not found."
}

$publishDir = Join-Path $root "artifacts\publish\$Rid"
$outDir = if ([System.IO.Path]::IsPathRooted($Output)) { $Output } else { Join-Path $root $Output }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }

dotnet publish (Join-Path $root "src\AirMarkdown.App\AirMarkdown.App.csproj") `
    -c Release -r $Rid --self-contained true `
    -p:PublishAot=true -p:StripSymbols=true `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

$assetName = "AirMarkdown-$version-$Rid.zip"
$assetPath = Join-Path $outDir $assetName
if (Test-Path $assetPath) { Remove-Item $assetPath -Force }
# SmallestSize uses deflate level 9. The default Optimal level is slightly over the
# 25 MiB budget after the math and Mermaid renderers are included.
Add-Type -AssemblyName System.IO.Compression.ZipFile
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $publishDir,
    $assetPath,
    [System.IO.Compression.CompressionLevel]::SmallestSize,
    $false)

$hash = (Get-FileHash $assetPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sumPath = Join-Path $outDir "SHA256SUMS.txt"
"$hash  $assetName" | Set-Content -Path $sumPath -Encoding ascii

Write-Host "Published $assetPath"
Write-Host "SHA256 $hash"
Write-Host "Size   $([math]::Round((Get-Item $assetPath).Length / 1MB, 2)) MiB"
