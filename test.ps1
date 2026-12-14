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

$sources = @()
$sources += Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
  Where-Object { $_.Name -ne 'Program.cs' } |
  ForEach-Object { $_.FullName }
$sources += Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Filter '*.cs' |
  ForEach-Object { $_.FullName }

$out = Join-Path $env:TEMP ('SecondDim-tests-' + [Guid]::NewGuid().ToString('N') + '.exe')
try {
  $cscArgs = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/codepage:65001',
    '/warn:4',
    "/out:$out",
    '/main:SecondDim.Tests.TestProgram',
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Runtime.Serialization.dll'
  ) + $sources

  & $csc @cscArgs
  $compile = $LASTEXITCODE
  if ($compile -ne 0) { throw "Test build failed with exit code $compile" }

  & $out
  $tests = $LASTEXITCODE
  if ($tests -ne 0) { throw "Tests failed with exit code $tests" }
}
finally {
  if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Force }
}
