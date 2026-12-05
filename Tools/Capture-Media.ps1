<#
.SYNOPSIS
    Records the README screenshots of Stackr Studio and the inspectors from a real Unity editor.

.DESCRIPTION
    Prepares the throwaway project of Tools/Test.ps1, opens it in the Unity editor (not batch mode: windows must
    be drawn) and runs Nekuzaky.Stackr.Dev.MediaCapture. The editor opens the demo, captures the Scene Sets and
    Audit tabs and the inspectors, enters Play Mode, captures the Live, Streaming and Map tabs, then quits. The images
    are copied to docs/images. Takes about a minute; do not touch the editor windows meanwhile.

    If Unity warns that it runs as administrator, choose to continue: the capture goes on by itself.

.PARAMETER Unity
    Path to Unity.exe. Defaults to $env:UNITY_EDITOR, then the Unity Hub install of the project's version.
#>
param([string]$Unity = $env:UNITY_EDITOR)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")

# Same project as the tests: package, demo and development tools.
& (Join-Path $PSScriptRoot "Test.ps1") -Unity $Unity -Platform EditMode | Out-Host
if (-not $Unity) {
    $version = (Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Select-String "m_EditorVersion:").ToString().Split(":")[1].Trim()
    $Unity = @("C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe", "D:/dev/apps/Unity/Editors/$version/Editor/Unity.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}

$project = Join-Path $root "Temp/StackrTestProject"
$output = Join-Path $project "Captures"
if (Test-Path $output) { Remove-Item -Recurse -Force $output }
$env:STACKR_CAPTURE_DIR = $output

Write-Host "Opening the editor to capture the screenshots..."
$process = Start-Process -FilePath $Unity -ArgumentList @("-projectPath", "`"$project`"", "-executeMethod", "Nekuzaky.Stackr.Dev.MediaCapture.Run", "-logFile", "`"$project/capture.log`"") -PassThru
$process.WaitForExit()

$images = Get-ChildItem $output -Filter *.png -ErrorAction SilentlyContinue
if (-not $images) { throw "No screenshot was captured, see $project/capture.log" }
foreach ($image in $images) {
    Copy-Item $image.FullName (Join-Path $root "docs/images/$($image.Name)") -Force
    Write-Host "  docs/images/$($image.Name)"
}
