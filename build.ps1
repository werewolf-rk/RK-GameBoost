$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { throw '.NET Framework C# compiler was not found.' }
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:work\RKGameBoost.ico /out:RKGameBoost.exe RKGameBoost.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
    Write-Host "Built RKGameBoost.exe"
} finally {
    Pop-Location
}
