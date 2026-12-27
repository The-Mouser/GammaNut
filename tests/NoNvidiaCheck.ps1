# Starts GammaNut.exe on a PC without an NVIDIA card. It has to say so, change nothing and end.
$ErrorActionPreference = 'Stop'
if (Test-Path "$env:WINDIR\System32\nvapi64.dll") { throw 'This PC has an NVIDIA driver, so the check says nothing here.' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$automation = [System.Windows.Automation.AutomationElement]
$settings = "$env:APPDATA\GammaNut"
if (Test-Path $settings) { throw "$settings exists already." }

function Test-Refusal([string[]] $arguments, [int] $quietSeconds) {
    $start = @{ FilePath = (Resolve-Path "$PSScriptRoot\..\GammaNut.exe"); PassThru = $true }
    if ($arguments) { $start.ArgumentList = $arguments }
    $app = Start-Process @start
    try {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        do {
            if ($app.HasExited) { throw 'GammaNut ended without a message.' }
            if ($clock.Elapsed.TotalSeconds -gt 40) { throw 'GammaNut showed no message.' }
            Start-Sleep -Milliseconds 250
            $app.Refresh()
        } while ($app.MainWindowHandle -eq [IntPtr]::Zero)
        if ($clock.Elapsed.TotalSeconds -lt $quietSeconds) { throw 'The message came before the sign-in wait was over.' }

        $window = $automation::FromHandle($app.MainWindowHandle)
        $texts = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        $message = ($texts | ForEach-Object { $_.Current.Name }) -join "`n"
        Write-Host "After $([int] $clock.Elapsed.TotalSeconds) s:`n$message`n"
        if ($message -notmatch 'only works with an NVIDIA graphics card') { throw 'That is not the NVIDIA message.' }

        [void] $app.CloseMainWindow()
        if (-not $app.WaitForExit(5000)) { throw 'GammaNut kept running.' }
        if (Test-Path $settings) { throw 'GammaNut wrote settings.' }
    }
    finally {
        if (-not $app.HasExited) { $app.Kill() }
    }
}

Test-Refusal @() 0
Test-Refusal @('--tray') 9
