param(
    [Parameter(Mandatory = $true)]
    [string]$Tag,
    [string]$Changelog = "",
    [string]$Output = "",
    [string]$Repository = "RyzenWang/AirMarkdown"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

if (-not $Changelog) {
    $Changelog = Join-Path $root "CHANGELOG.md"
} elseif (-not [System.IO.Path]::IsPathRooted($Changelog)) {
    $Changelog = Join-Path $root $Changelog
}

if (-not $Output) {
    $Output = Join-Path $root "release-notes.md"
} elseif (-not [System.IO.Path]::IsPathRooted($Output)) {
    $Output = Join-Path $root $Output
}

if (-not (Test-Path -LiteralPath $Changelog)) {
    throw "CHANGELOG not found: $Changelog"
}

$tagVersion = $Tag.Trim().TrimStart('v', 'V')
$lines = Get-Content -LiteralPath $Changelog -Encoding UTF8
$start = -1
$headingVersion = ""
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match '^##\s+(\S+)') {
        $candidate = $Matches[1]
        if ($candidate -eq $tagVersion -or $candidate.StartsWith("$tagVersion.")) {
            $start = $i
            $headingVersion = $candidate
            break
        }
    }
}

if ($start -lt 0) {
    throw "No CHANGELOG section found for tag '$Tag' (looked for version '$tagVersion')."
}

$end = $lines.Count
for ($i = $start + 1; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match '^##\s+') {
        $end = $i
        break
    }
}

$section = (($lines[$start..($end - 1)]) -join "`n").Trim()
$propsPath = Join-Path $root "Directory.Build.props"
[xml]$props = Get-Content -LiteralPath $propsPath -Raw -Encoding UTF8
$version = @($props.Project.PropertyGroup.Version) | Where-Object { $_ } | Select-Object -First 1
if (-not $version) {
    $version = $headingVersion
}

$previous = $null
try {
    $previous = (& git -C $root describe --tags --abbrev=0 "$Tag^" 2>$null | Select-Object -First 1)
} catch {
    $previous = $null
}

$body = @(
    $section
    ""
    "### 安装包"
    ""
    "- ``AirMarkdown-$version-win-x64.zip`` — Windows x64 便携版，未签名。Windows SmartScreen 首次运行会拦截一次；确认来源后选择「更多信息 → 仍要运行」。"
    "- ``SHA256SUMS.txt`` 与 zip 同目录；本版本仅提供 Windows x64 构建。"
    "- 源码标签：``$($Tag.Trim())``。"
)

if ($previous) {
    $body += ""
    $body += "**Full Changelog**: https://github.com/$Repository/compare/$previous...$($Tag.Trim())"
}

$text = (($body -join "`n").TrimEnd()) + "`n"
[System.IO.File]::WriteAllText($Output, $text, [System.Text.UTF8Encoding]::new($false))
Write-Output "Wrote $Output ($($text.Length) chars, changelog $headingVersion, package $version)."
