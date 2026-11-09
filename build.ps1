# Builds StartupManager.exe using the C# compiler built into every copy of Windows
# (.NET Framework's csc.exe) - no SDK download required.

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    Write-Error "Could not find csc.exe. This script requires .NET Framework 4.x, which ships with Windows."
    exit 1
}

$out = Join-Path $PSScriptRoot "StartupManager.exe"
$src = Join-Path $PSScriptRoot "Program.cs"

& $csc /nologo /target:winexe /out:"$out" /platform:anycpu `
    /reference:System.dll,System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll,System.Core.dll `
    "$src"

if ($LASTEXITCODE -eq 0) {
    Write-Output "Built: $out"
} else {
    Write-Error "Build failed."
    exit 1
}
