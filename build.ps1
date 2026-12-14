$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
  throw "C# compiler not found: $csc"
}

$icon = Join-Path $root 'assets\app.ico'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'tools\make-icon.ps1') -Output $icon
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }

$args = @(
  '/nologo',
  '/target:winexe',
  '/platform:anycpu',
  '/optimize+',
  '/codepage:65001',
  "/out:$(Join-Path $dist 'SecondDim.exe')",
  "/win32icon:$icon",
  "/win32manifest:$(Join-Path $root 'src\app.manifest')",
  '/reference:System.dll',
  '/reference:System.Core.dll',
  '/reference:System.Drawing.dll',
  '/reference:System.Windows.Forms.dll',
  '/reference:System.Runtime.Serialization.dll'
) + $sources

& $csc @args
if ($LASTEXITCODE -ne 0) {
  throw "Build failed with exit code $LASTEXITCODE"
}

$exe = Join-Path $dist 'SecondDim.exe'
$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1KB, 0)
Write-Output "OK: $exe ($size KB)"
