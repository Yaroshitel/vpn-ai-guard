$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Could not find .NET Framework C# compiler at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$outExe = Join-Path $distDir "VpnAiGuard.exe"
$sources = @(
    (Join-Path $root "src\Config.cs"),
    (Join-Path $root "src\VpnMonitor.cs"),
    (Join-Path $root "src\ProcessKiller.cs"),
    (Join-Path $root "src\TrayIcons.cs"),
    (Join-Path $root "src\MainForm.cs"),
    (Join-Path $root "src\Program.cs")
)

$refs = @(
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Management.dll",
    "System.Web.Extensions.dll",
    "System.Windows.Forms.dll"
)

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/out:$outExe"
) + ($refs | ForEach-Object { "/reference:$_" }) + $sources

Write-Host "Compiling VpnAiGuard.exe..."
& $csc @argsList

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Build succeeded: $outExe"
