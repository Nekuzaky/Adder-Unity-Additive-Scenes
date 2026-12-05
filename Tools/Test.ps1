<#
.SYNOPSIS
    Runs the Stackr tests in a throwaway Unity project, so it works while the repository is open in the editor.

.DESCRIPTION
    Creates Temp/StackrTestProject with the package (file: reference, testable), the demo and the development
    tools, then runs the EditMode and PlayMode suites in batch mode and prints a summary.

.PARAMETER Unity
    Path to Unity.exe. Defaults to $env:UNITY_EDITOR, then the Unity Hub install of the version in
    ProjectSettings/ProjectVersion.txt.

.PARAMETER Platform
    EditMode, PlayMode or All (default).

.PARAMETER Capture
    Saves the demo screenshot to docs/images/demo.png.

.PARAMETER Filter
    Runs only the tests whose name matches (Unity's -testFilter), for example TrailerCapture.
#>
param(
    [string]$Unity = $env:UNITY_EDITOR,
    [ValidateSet("EditMode", "PlayMode", "All")][string]$Platform = "All",
    [switch]$Capture,
    [string]$Filter
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$project = Join-Path $root "Temp/StackrTestProject"

if (-not $Unity) {
    $version = (Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Select-String "m_EditorVersion:").ToString().Split(":")[1].Trim()
    $candidates = @(
        "C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe",
        "D:/dev/apps/Unity/Editors/$version/Editor/Unity.exe"
    )
    $Unity = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Unity -or -not (Test-Path $Unity)) { throw "Unity.exe not found. Pass -Unity or set UNITY_EDITOR." }

# Another editor version gets its own project, so testing on it never upgrades or downgrades the main one.
$projectVersion = (Get-Content (Join-Path $root "ProjectSettings/ProjectVersion.txt") | Select-String "m_EditorVersion:").ToString().Split(":")[1].Trim()
$unityVersion = (Split-Path (Split-Path (Split-Path $Unity -Parent) -Parent) -Leaf)
if ($unityVersion -match "^\d{4}\." -and $unityVersion -ne $projectVersion) { $project = Join-Path $root "Temp/StackrTestProject-$unityVersion" }

New-Item -ItemType Directory -Force (Join-Path $project "Packages") | Out-Null
New-Item -ItemType Directory -Force (Join-Path $project "Assets") | Out-Null
$package = (Join-Path $root "Packages/com.nekuzaky.stackr").Replace("\", "/")
@"
{
  "dependencies": {
    "com.nekuzaky.stackr": "file:$package",
    "com.unity.test-framework": "1.6.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.imageconversion": "1.0.0",
    "com.unity.modules.jsonserialize": "1.0.0"
  },
  "testables": [ "com.nekuzaky.stackr" ]
}
"@ | ForEach-Object { [System.IO.File]::WriteAllText((Join-Path $project "Packages/manifest.json"), $_) } # No BOM: Unity rejects it.

foreach ($folder in "Demo", "Dev") {
    $target = Join-Path $project "Assets/$folder"
    if (Test-Path $target) { Remove-Item -Recurse -Force $target }
    Copy-Item -Recurse (Join-Path $root "Assets/$folder") $target
    Copy-Item (Join-Path $root "Assets/$folder.meta") (Join-Path $project "Assets/$folder.meta")
}

# The script examples of the documentation compile with the tests.
$examples = Join-Path $project "Assets/ScriptExamples"
if (Test-Path $examples) { Remove-Item -Recurse -Force $examples }
Copy-Item -Recurse (Join-Path $root "Packages/com.nekuzaky.stackr/Samples~/ScriptExamples") $examples

if ($Capture) { $env:STACKR_CAPTURE = (Join-Path $root "docs/images/demo.png") }

$platforms = if ($Platform -eq "All") { @("EditMode", "PlayMode") } else { @($Platform) }
$failed = 0
foreach ($p in $platforms) {
    $results = Join-Path $project "$p-results.xml"
    $log = Join-Path $project "$p.log"
    if (Test-Path $results) { Remove-Item $results }
    Write-Host "Running $p tests..."
    $arguments = @("-batchmode", "-projectPath", $project, "-runTests", "-testPlatform", $p, "-testResults", $results, "-logFile", $log)
    if ($Filter) { $arguments += @("-testFilter", $Filter) }
    & $Unity @arguments | Out-Null
    if (-not (Test-Path $results)) {
        Select-String -Path $log -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line -ForegroundColor Red }
        throw "$p tests did not run, see $log"
    }
    [xml]$xml = Get-Content $results
    $run = $xml.'test-run'
    $color = if ($run.failed -eq "0") { "Green" } else { "Red" }
    Write-Host ("{0}: {1} passed, {2} failed, {3} total" -f $p, $run.passed, $run.failed, $run.total) -ForegroundColor $color
    $xml.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
        Write-Host ("  FAIL {0}`n       {1}" -f $_.fullname, $_.failure.message.'#cdata-section'.Trim()) -ForegroundColor Red
    }
    $failed += [int]$run.failed
}
exit $failed
