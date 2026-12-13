$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Could not find .NET Framework C# compiler at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# 1. Build Safe Kill-Switch Tester (DummyAiApp)
Get-Process -Name "DummyAiApp" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$testerExe = Join-Path $distDir "DummyAiApp.exe"
$testerSources = @(
    (Join-Path $root "tester\src\DummyAiApp.cs")
)
$testerRefs = @(
    "System.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll"
)
$testerArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/out:$testerExe"
) + ($testerRefs | ForEach-Object { "/reference:$_" }) + $testerSources

Write-Host "Compiling DummyAiApp.exe..."
& $csc @testerArgs
if ($LASTEXITCODE -ne 0) {
    throw "DummyAiApp compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $testerExe"

# 2. Build VPN AI Guard
$guardWasRunning = $false
$guardLocked = $false
$runningGuard = Get-Process -Name "VpnAiGuard" -ErrorAction SilentlyContinue
if ($runningGuard) {
    $guardWasRunning = $true
    Write-Host "Stopping running VpnAiGuard.exe before rebuild..."
    try {
        $runningGuard | Stop-Process -Force -ErrorAction Stop
        Start-Sleep -Milliseconds 300
    } catch {
        $guardLocked = $true
        Write-Warning "VpnAiGuard.exe is running with elevated privileges and could not be stopped automatically."
    }
}

$guardExe = Join-Path $distDir "VpnAiGuard.exe"
$guardOut = if ($guardLocked) { Join-Path $distDir "VpnAiGuard.new.exe" } else { $guardExe }
$guardSources = @(
    (Join-Path $root "guard\src\Config.cs"),
    (Join-Path $root "guard\src\VpnMonitor.cs"),
    (Join-Path $root "guard\src\ProcessKiller.cs"),
    (Join-Path $root "guard\src\TrayIcons.cs"),
    (Join-Path $root "guard\src\MainForm.cs"),
    (Join-Path $root "guard\src\Program.cs")
)
$guardRefs = @(
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Management.dll",
    "System.Web.Extensions.dll",
    "System.Windows.Forms.dll"
)
$guardArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/out:$guardOut"
) + ($guardRefs | ForEach-Object { "/reference:$_" }) + $guardSources

Write-Host "Compiling VpnAiGuard..."
& $csc @guardArgs
if ($LASTEXITCODE -ne 0) {
    throw "VpnAiGuard compilation failed with exit code $LASTEXITCODE"
}

if ($guardLocked) {
    Write-Host "Verified build at: $guardOut"
    Write-Host "Note: Exit the running VpnAiGuard tray app and replace VpnAiGuard.exe (or re-run build.ps1) to apply the update."
} else {
    Write-Host "Built: $guardExe"
    if ($guardWasRunning) {
        Write-Host "Relaunching VpnAiGuard.exe in system tray..."
        Start-Process -FilePath $guardExe -ArgumentList "--minimized"
    }
}
