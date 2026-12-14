$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
  $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
  throw "C# compiler not found: $csc"
}

$dist = Join-Path $root 'dist'
$exe = Join-Path $dist 'SecondDim.exe'
if (Test-Path -LiteralPath $exe) {
  try {
    $stream = [System.IO.File]::Open($exe, 'Open', 'ReadWrite', 'None')
    $stream.Dispose()
  }
  catch [System.IO.IOException] {
    Write-Host "SecondDim is running. Exit it from the tray menu and run the build again."
    exit 1
  }
}

$icon = Join-Path $root 'assets\app.ico'
$iconScript = Join-Path $root 'tools\make-icon.ps1'
$needIcon = -not (Test-Path -LiteralPath $icon)
if (-not $needIcon) {
  $needIcon = (Get-Item -LiteralPath $icon).LastWriteTime -lt (Get-Item -LiteralPath $iconScript).LastWriteTime
}
if ($needIcon) {
  & powershell -NoProfile -ExecutionPolicy Bypass -File $iconScript -Output $icon
  if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }

$cscArgs = @(
  '/nologo',
  '/target:winexe',
  '/platform:anycpu',
  '/optimize+',
  '/codepage:65001',
  "/out:$exe",
  "/win32icon:$icon",
  "/win32manifest:$(Join-Path $root 'src\app.manifest')",
  '/reference:System.dll',
  '/reference:System.Core.dll',
  '/reference:System.Drawing.dll',
  '/reference:System.Windows.Forms.dll',
  '/reference:System.Runtime.Serialization.dll'
) + $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
  throw "Build failed with exit code $LASTEXITCODE"
}

$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1KB, 0)
Write-Output "OK: $exe ($size KB)"
