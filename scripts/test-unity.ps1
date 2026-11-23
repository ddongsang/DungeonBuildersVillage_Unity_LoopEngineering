# Unity batchmode tests. Cannot run while a Unity Editor has THIS project open.
# Usage: powershell -File scripts/test-unity.ps1 [-Platform EditMode|PlayMode] [-UnityPath <Unity.exe>]
# Unity path lookup order: -UnityPath, env UNITY_EDITOR_PATH, default install path.
# Output is English on purpose: Windows PowerShell 5.1 reads BOM-less UTF-8 as ANSI and garbles other languages.
#
# Exit codes:
#   0   all tests passed
#   2   tests failed (also Unity's own code for failed tests)
#   10  NOT RUN: an Editor has this project open (not a test failure)
#   11  NOT RUN: Unity.exe not found
#   198 NOT RUN: Unity license problem (sign in to Unity Hub)
#   other: Unity run error, see the log
# -ParseOnly <results.xml>: only print the summary of an existing results file (used to test the parser).
param(
    [string]$Platform = "EditMode",
    [string]$UnityPath = $env:UNITY_EDITOR_PATH,
    [string]$ParseOnly = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$version = "6000.3.23f1"

function Write-TestSummary([string]$resultsPath) {
    if (-not (Test-Path $resultsPath)) {
        Write-Host "No results file: $resultsPath"
        return $null
    }
    $xml = [xml](Get-Content -Path $resultsPath -Encoding UTF8)
    $run = $xml.'test-run'
    Write-Host ("Result: {0}  total={1} passed={2} failed={3} skipped={4} inconclusive={5}" -f $run.result, $run.total, $run.passed, $run.failed, $run.skipped, $run.inconclusive)
    $failed = @($xml.SelectNodes('//test-case[@result="Failed"]'))
    foreach ($t in $failed) {
        Write-Host ("FAILED  " + $t.fullname)
        $msg = $t.SelectSingleNode('failure/message')
        if ($msg -ne $null) { Write-Host ("        " + $msg.InnerText.Trim()) }
    }
    return [int]$run.failed
}

if ($ParseOnly) {
    $f = Write-TestSummary $ParseOnly
    if ($f -gt 0) { exit 2 } else { exit 0 }
}

# 1) Refuse to run if an Editor has this project open. Detect by executable path, not by name:
#    the Unity Hub helper (unity.exe serve) matches by name but is not an Editor.
#    Editors of OTHER projects (e.g. FantasyManager) do not block. An Editor whose command line
#    cannot be read is treated as blocking (safe side).
$editors = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
    Where-Object { $_.ExecutablePath -like '*\Editor\Unity.exe' })
foreach ($e in $editors) {
    $cmd = $e.CommandLine
    if ([string]::IsNullOrEmpty($cmd) -or $cmd.ToLower().Replace('/', '\').Contains($root.ToLower())) {
        Write-Host "NOT RUN: a Unity Editor (PID $($e.ProcessId)) has this project open."
        Write-Host "Close it and run again (the project is locked while the Editor is open). This is not a test failure."
        exit 10
    }
}

if (-not $UnityPath) {
    $UnityPath = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
}
if (-not (Test-Path $UnityPath)) {
    Write-Host "NOT RUN: Unity.exe not found: $UnityPath  (set UNITY_EDITOR_PATH or pass -UnityPath)"
    exit 11
}

# 2) Results and log go under Logs/cli (git-ignored, survives Unity launches). Absolute paths.
$resultsDir = Join-Path $root "Logs/cli"
New-Item -ItemType Directory -Force -Path $resultsDir | Out-Null
$results = Join-Path $resultsDir "unity-$Platform-results.xml"
$log = Join-Path $resultsDir "unity-$Platform.log"
if (Test-Path $results) { Remove-Item $results -Force }

$unityArgs = @(
    "-batchmode", "-nographics",
    "-projectPath", "`"$root`"",
    "-runTests", "-testPlatform", $Platform,
    "-testResults", "`"$results`"",
    "-logFile", "`"$log`""
)

# -Wait would also wait for Unity's child processes (the C# compiler server dotnet.exe stays alive ~10 minutes
# after the run), so wait for the Unity process itself only. Reading Handle first keeps ExitCode available.
$p = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru -NoNewWindow
$null = $p.Handle
$p.WaitForExit()
$code = $p.ExitCode
Write-Host "Unity exit code: $code  (0=passed, 2=tests failed, 198=license, other=run error)"
Write-Host "Results: $results"
Write-Host "Log:     $log"

if ($code -eq 198) {
    Write-Host "NOT RUN: Unity license problem. Sign in to Unity Hub and run again."
    exit 198
}

$failedCount = Write-TestSummary $results
if ($code -ne 0 -and $code -ne 2 -and (Test-Path $log)) {
    Write-Host "Run error. Last error lines from the log:"
    Select-String -Path $log -Pattern 'error|exception|Exiting with code' -CaseSensitive:$false |
        Select-Object -Last 8 | ForEach-Object { Write-Host ("  " + $_.Line) }
}
exit $code
