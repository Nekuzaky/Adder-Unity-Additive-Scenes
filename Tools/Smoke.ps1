<#
.SYNOPSIS
    Builds the Adder demo as a Windows player and runs it for 40 seconds, checking Adder every frame.

.DESCRIPTION
    Prepares the throwaway project of Tools/Test.ps1, builds the demo (Nekuzaky.Adder.Dev.PlayerBuild), then starts
    the player without a window with -adderSmoke: Nekuzaky.Adder.Dev.PlayerSmoke watches the streaming, compares
    Adder with SceneManager every frame, fails on any error logged, and quits with 0 (pass) or 1 (fail).

.PARAMETER Release
    Builds a release player instead of a development one (the debug overlay must then be gone).

.PARAMETER NoCleanup
    Turns off the asset cleanup after unloads (m_unloadUnusedAssets), to compare frame times with and without it.

.PARAMETER Unity
    Path to Unity.exe. Defaults to $env:UNITY_EDITOR, then the Unity Hub install of the project's version.
#>
param([switch]$Release, [switch]$NoCleanup, [string]$Unity = $env:UNITY_EDITOR)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$project = Join-Path $root "Temp/AdderTestProject"

# Same project as the tests: package, demo and development tools, refreshed from the repository.
& (Join-Path $PSScriptRoot "Test.ps1") -Unity $Unity -Platform EditMode -Filter "Nekuzaky.Adder.Tests.StatsTests" | Out-Host
if (-not $Unity) {
    $version = (Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Select-String "m_EditorVersion:").ToString().Split(":")[1].Trim()
    $Unity = @("C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe", "D:/dev/apps/Unity/Editors/$version/Editor/Unity.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}

$kind = if ($Release) { "release" } else { "development" }
$build = Join-Path $project "Build/$kind"
if (Test-Path $build) { Remove-Item -Recurse -Force $build }
$env:ADDER_BUILD_DIR = $build
$env:ADDER_BUILD_RELEASE = if ($Release) { "1" } else { "0" }

Write-Host "Building the demo ($kind)..."
$buildLog = Join-Path $project "build-$kind.log"
$process = Start-Process -FilePath $Unity -ArgumentList @("-batchmode", "-nographics", "-projectPath", "`"$project`"", "-executeMethod", "Nekuzaky.Adder.Dev.PlayerBuild.Run", "-logFile", "`"$buildLog`"") -PassThru -Wait
Select-String -Path $buildLog -Pattern "\[Adder\] Player build" | ForEach-Object { Write-Host $_.Line }
if ($process.ExitCode -ne 0) { throw "The build failed, see $buildLog" }

Write-Host "Running the player for 40 seconds..."
$smokeLog = Join-Path $project "smoke-$kind.log"
$arguments = @("-batchmode", "-adderSmoke", "-logFile", "`"$smokeLog`"")
if ($NoCleanup) { $arguments += "-adderNoCleanup" }
$player = Start-Process -FilePath (Join-Path $build "AdderDemo.exe") -ArgumentList $arguments -PassThru -Wait
Select-String -Path $smokeLog -Pattern "\[Smoke\]" | ForEach-Object { Write-Host $_.Line }
if ($player.ExitCode -ne 0) { throw "The smoke run failed (exit code $($player.ExitCode)), see $smokeLog" }
Write-Host "Smoke run ($kind): PASS"
