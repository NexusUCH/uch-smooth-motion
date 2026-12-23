# Builds the drag-in folder build\UCH Smooth Motion (UCHSmoothMotion.dll + manifest + README + icon) with the
# .NET Framework compiler that ships with Windows.
# Usage: .\build.ps1                                          (finds the game through Steam)
#        .\build.ps1 -GamePath "D:\Games\Ultimate Chicken Horse"
#        .\build.ps1 -Install          (also copies the folder into BepInEx\plugins\UCH Smooth Motion)
param(
    [string]$GamePath,
    [switch]$Install
)
$ErrorActionPreference = 'Stop'

function Find-Game {
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (-not $steam) { return $null }
    $libraries = @($steam)
    $list = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $list) {
        foreach ($match in [regex]::Matches([IO.File]::ReadAllText($list), '"path"\s+"([^"]+)"')) { $libraries += $match.Groups[1].Value.Replace('\\', '\') }
    }
    foreach ($library in $libraries) {
        $game = [IO.Path]::Combine($library, 'steamapps\common\Ultimate Chicken Horse')
        if (Test-Path -LiteralPath $game) { return $game }
    }
    return $null
}

if (-not $GamePath) { $GamePath = Find-Game }
if (-not $GamePath) { throw 'Ultimate Chicken Horse not found. Pass -GamePath.' }
$managed = [IO.Path]::Combine($GamePath, 'UltimateChickenHorse_Data\Managed')
$core = [IO.Path]::Combine($GamePath, 'BepInEx\core')
if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($managed, 'Assembly-CSharp.dll')))) { throw "Game not found at '$GamePath'. Pass -GamePath." }
if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($core, 'BepInEx.dll')))) { throw "BepInEx 5 not installed in '$GamePath'." }

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$package = Join-Path $PSScriptRoot 'build\UCH Smooth Motion'
New-Item -ItemType Directory -Force $package | Out-Null
$output = Join-Path $package 'UCHSmoothMotion.dll'
$options = @('/nologo', '/langversion:5', '/nostdlib+', '/target:library', '/optimize+', '/debug-', '/warn:4', '/warnaserror+', "/out:`"$output`"")
foreach ($reference in Get-ChildItem -LiteralPath $managed -Filter '*.dll') { $options += "/reference:`"$($reference.FullName)`"" }
foreach ($name in 'BepInEx.dll', '0Harmony.dll') { $options += "/reference:`"$([IO.Path]::Combine($core, $name))`"" }
foreach ($source in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Source') -Filter '*.cs') { $options += "`"$($source.FullName)`"" }
# A response file keeps the command line short, wherever the game is installed.
$response = Join-Path $PSScriptRoot 'build\csc.rsp'
[IO.File]::WriteAllLines($response, [string[]]$options, (New-Object Text.UTF8Encoding $true))
$result = & $compiler /noconfig "@$response"
$code = $LASTEXITCODE
Remove-Item -LiteralPath $response
if ($code -ne 0) { throw ($result -join [Environment]::NewLine) }
Copy-Item (Join-Path $PSScriptRoot 'package\*') $package -Force
Write-Output "Built $package"
if ($Install) {
    $target = [IO.Path]::Combine($GamePath, 'BepInEx\plugins\UCH Smooth Motion')
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item (Join-Path $package '*') $target -Force
    Write-Output "Installed to $target"
}
