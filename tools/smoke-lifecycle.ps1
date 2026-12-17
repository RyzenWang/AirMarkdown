param(
    [string]$Exe = "artifacts/publish/win-x64/AirMarkdown.exe",
    [int]$TimeoutSeconds = 20,
    [switch]$KeepTemp,
    # GitHub-hosted Windows runners have no interactive desktop for UI Automation;
    # they still verify the plain launch -> window -> close -> exit path. The full
    # command-palette and discard scenarios run locally or in an interactive session.
    [switch]$PlainOnly
)

# Process-level regression for the close paths that cannot be covered by headless xUnit:
# a clean close, closing with the command palette open, and closing a dirty document and
# choosing Discard. The UI Automation dependency is Windows-only (the shipped app is too).
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not [System.IO.Path]::IsPathRooted($Exe)) {
    $Exe = Join-Path $root $Exe
}
if (-not (Test-Path -LiteralPath $Exe)) {
    throw "Executable not found: $Exe"
}

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class LifecycleWindowEnum
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public static IntPtr[] VisibleHandles(int processId)
    {
        var result = new List<IntPtr>();
        EnumWindows((handle, _) =>
        {
            GetWindowThreadProcessId(handle, out var owner);
            if (owner == processId && IsWindowVisible(handle))
            {
                result.Add(handle);
            }
            return true;
        }, IntPtr.Zero);
        return result.ToArray();
    }
}
'@

$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$envNames = @("AIRMARKDOWN_SETTINGS_DIR", "AIRMARKDOWN_DRAFTS_DIR", "AIRMARKDOWN_HISTORY_DIR")
$oldEnv = @{}
foreach ($name in $envNames) {
    $oldEnv[$name] = [Environment]::GetEnvironmentVariable($name, "Process")
}

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ("airmarkdown-smoke-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $temp | Out-Null
$document = Join-Path $temp "smoke.md"
$original = "# Smoke test`n`nbody`n"
[System.IO.File]::WriteAllText($document, $original, [System.Text.UTF8Encoding]::new($false))
$env:AIRMARKDOWN_SETTINGS_DIR = Join-Path $temp "settings"
$env:AIRMARKDOWN_DRAFTS_DIR = Join-Path $temp "drafts"
$env:AIRMARKDOWN_HISTORY_DIR = Join-Path $temp "history"

function Get-ProcessWindows([int]$ProcessId) {
    $windows = @()
    foreach ($handle in [LifecycleWindowEnum]::VisibleHandles($ProcessId)) {
        try {
            $element = $AE::FromHandle($handle)
            if ($element) {
                $windows += $element
            }
        } catch {
            # A window may disappear between enumeration and observation.
        }
    }
    return $windows
}

function Wait-MainWindow($Process, [int]$Timeout) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Timeout) {
        if ($Process.HasExited) {
            throw "AirMarkdown exited before showing its window (exit $($Process.ExitCode))."
        }

        $Process.Refresh()
        if ($Process.MainWindowHandle -ne [IntPtr]::Zero) {
            $window = $AE::FromHandle($Process.MainWindowHandle)
            if ($window -and $window.Current.Name -like "*AirMarkdown*") {
                return $window
            }
        }

        Start-Sleep -Milliseconds 150
    }

    throw "Timed out waiting for the AirMarkdown main window."
}

function Find-NamedButton($Root, [string[]]$Names) {
    foreach ($name in $Names) {
        $condition = New-Object System.Windows.Automation.AndCondition(
            (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::Button)),
            (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)))
        $button = $Root.FindFirst($TS::Descendants, $condition)
        if ($button) {
            return $button
        }
    }

    return $null
}

function Wait-Button($Root, [string[]]$Names, [int]$Timeout) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Timeout) {
        $button = Find-NamedButton $Root $Names
        if ($button) {
            return $button
        }

        Start-Sleep -Milliseconds 150
    }

    throw "Timed out waiting for button: $($Names -join ' / ')"
}

function Invoke-Button($Button) {
    $pattern = $Button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
}

function Wait-DialogFor($Process, [int]$Timeout) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Timeout) {
        if ($Process.HasExited) {
            throw "AirMarkdown exited without opening the unsaved-changes dialog."
        }

        foreach ($window in Get-ProcessWindows $Process.Id) {
            if ($window.Current.Name -in @("还有没保存的修改。", "There are unsaved changes.")) {
                return $window
            }
        }

        Start-Sleep -Milliseconds 150
    }

    throw "Timed out waiting for the unsaved-changes dialog."
}

function Start-App([string]$Path) {
    return Start-Process -FilePath $Exe -ArgumentList ('"' + $Path + '"') -PassThru
}

function Assert-Exited($Process, [string]$Scenario) {
    if (-not $Process.WaitForExit($TimeoutSeconds * 1000)) {
        throw "$Scenario left AirMarkdown running (PID $($Process.Id))."
    }
}

$failures = @()
try {
    # 1. Plain close exits.
    $process = Start-App $document
    try {
        $main = Wait-MainWindow $process $TimeoutSeconds
        $process.CloseMainWindow() | Out-Null
        Assert-Exited $process "Plain close"
        Write-Output "PASS plain close"
    } finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }

    if ($PlainOnly) {
        Write-Output "SKIP command palette smoke (-PlainOnly; requires an interactive desktop)"
        Write-Output "SKIP discard smoke (-PlainOnly; requires an interactive desktop)"
        return
    }

    # 2. Closing the main window while the command palette is open also exits.
    $process = Start-App $document
    try {
        $main = Wait-MainWindow $process $TimeoutSeconds
        $paletteButton = Wait-Button $main @("命令面板", "Command palette") $TimeoutSeconds
        Invoke-Button $paletteButton
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $paletteOpen = $false
        while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds -and -not $paletteOpen) {
            $paletteOpen = @(Get-ProcessWindows $process.Id | Where-Object { $_.Current.Name -in @("命令面板", "Command palette") }).Count -gt 0
            if (-not $paletteOpen) { Start-Sleep -Milliseconds 150 }
        }
        if (-not $paletteOpen) { throw "Command palette did not open." }

        $process.CloseMainWindow() | Out-Null
        Assert-Exited $process "Close with command palette open"
        Write-Output "PASS close with command palette open"
    } finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }

    # 3. Dirty document -> close -> Discard -> process exits and the file stays untouched.
    $process = Start-App $document
    try {
        $main = Wait-MainWindow $process $TimeoutSeconds
        $bold = Wait-Button $main @("加粗", "Bold") $TimeoutSeconds
        Invoke-Button $bold
        Start-Sleep -Milliseconds 500
        $process.CloseMainWindow() | Out-Null
        $dialog = Wait-DialogFor $process $TimeoutSeconds
        $discard = Wait-Button $dialog @("丢弃", "Discard") $TimeoutSeconds
        Invoke-Button $discard
        Assert-Exited $process "Discard on close"
        $after = [System.IO.File]::ReadAllText($document)
        if ($after -ne $original) {
            throw "Discard unexpectedly changed the file on disk."
        }
        Write-Output "PASS discard on close"
    } finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }
} catch {
    $failures += $_.Exception.Message
    throw
} finally {
    foreach ($name in $envNames) {
        if ($null -eq $oldEnv[$name]) {
            Remove-Item "Env:$name" -ErrorAction SilentlyContinue
        } else {
            Set-Item "Env:$name" $oldEnv[$name]
        }
    }

    if (-not $KeepTemp) {
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    } else {
        Write-Output "Temp kept at $temp"
    }
}
