# Compiles Source\Responsive.cs with the stand-ins in SnapOnJumpTests.cs and runs the checks. Needs no game files.
$ErrorActionPreference = 'Stop'
$build = Join-Path (Split-Path $PSScriptRoot) 'build'
New-Item -ItemType Directory -Force $build | Out-Null
$exe = Join-Path $build 'SnapOnJumpTests.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /noconfig /langversion:5 /target:exe /warn:4 /warnaserror+ /nowarn:0649 "/out:$exe" (Join-Path $PSScriptRoot 'SnapOnJumpTests.cs') (Join-Path $PSScriptRoot '..\Source\Responsive.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }