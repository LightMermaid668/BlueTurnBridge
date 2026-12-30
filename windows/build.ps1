# Builds BlueTurnBridge.exe using the C# compiler bundled with .NET Framework 4.x.
# (No Visual Studio or .NET SDK required.)
$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $here 'dist'
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir | Out-Null
}
$outExe = Join-Path $outDir 'BlueTurnBridge.exe'
& $csc /nologo /target:winexe "/out:$outExe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll `
    (Join-Path $here 'BlueTurnBridge.cs')
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $outExe"
