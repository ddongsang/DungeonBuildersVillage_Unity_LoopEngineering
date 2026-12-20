# PR 검사: Core 테스트, Core 순수성, .meta 짝. 모두 통과하면 종료 코드 0.
# Windows PowerShell 5.1과 pwsh(Linux) 양쪽에서 돈다. 결과 요약은 -SummaryPath에 Markdown으로 쓴다.
param(
    [string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$SummaryPath = (Join-Path ([IO.Path]::GetTempPath()) "pr-check-summary.md")
)
$ErrorActionPreference = "Stop"
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8

# 1) Core 테스트
$results = Join-Path ([IO.Path]::GetTempPath()) ("pr-check-" + [Guid]::NewGuid().ToString("N"))
$proj = Join-Path $Root "Tools/CoreTests/DBV.Core.Tests.csproj"
$log = & dotnet test $proj --nologo --verbosity minimal --logger "trx;LogFileName=core.trx" --results-directory $results
$testExit = $LASTEXITCODE
$log | ForEach-Object { Write-Host $_ }

$testDetail = @()
$counts = ""
$trx = Join-Path $results "core.trx"
if (Test-Path $trx) {
    [xml]$xml = Get-Content $trx -Raw -Encoding UTF8
    $c = $xml.TestRun.ResultSummary.Counters
    $counts = " (통과 $($c.passed) / 전체 $($c.total))"
    $testDetail = @($xml.TestRun.Results.UnitTestResult | Where-Object { $_.outcome -eq "Failed" } | ForEach-Object { $_.testName })
}
# 빌드 오류면 trx가 없으므로 컴파일 오류 줄을 남긴다.
if ($testExit -ne 0 -and $testDetail.Count -eq 0) {
    $testDetail = @($log | Where-Object { $_ -match ": error " } | ForEach-Object { $_.Replace($Root, "").Trim() } | Sort-Object -Unique)
}

# 2) Core 순수성 (주석 줄 제외)
$forbidden = "\bUnityEngine\b|\bUnityEditor\b|\bDateTime\.(Utc)?Now\b|\bSystem\.Random\b|\bnew\s+Random\s*\("
$core = Join-Path $Root "Assets/Scripts/Core"
$purity = @(Get-ChildItem $core -Recurse -Filter *.cs |
    Select-String -Pattern $forbidden -CaseSensitive |
    Where-Object { $_.Line.TrimStart() -notmatch "^(//|\*|/\*)" } |
    ForEach-Object { "{0}:{1}" -f $_.Path.Substring($Root.Length).TrimStart("\", "/").Replace("\", "/"), $_.LineNumber })

# 3) .meta 짝 (Git에 올라간 파일 기준)
$tracked = @(& git -C $Root -c core.quotepath=false ls-files -- Assets)
if ($LASTEXITCODE -ne 0 -or $tracked.Count -eq 0) { throw "git ls-files 실패" }
$set = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
foreach ($f in $tracked) {
    # Unity가 무시하는 이름(.으로 시작하거나 ~로 끝남)은 .meta가 없다.
    if ($f -match "(^|/)\.|~(/|$)") { continue }
    [void]$set.Add($f)
}
$items = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
foreach ($f in @($set)) {
    if ($f.EndsWith(".meta")) { continue }
    $p = $f
    while ($p -ne "Assets") {
        [void]$items.Add($p)
        $p = $p.Substring(0, $p.LastIndexOf("/"))
    }
}
$meta = @()
foreach ($i in $items) { if (-not $set.Contains("$i.meta")) { $meta += "meta 없음: $i" } }
foreach ($f in $set) {
    if ($f.EndsWith(".meta")) {
        $target = $f.Substring(0, $f.Length - 5)
        # 빈 폴더의 .meta는 Git에 폴더가 없으므로 여기서 걸린다. Unity도 다시 지우는 파일이다.
        if (-not $items.Contains($target)) { $meta += "대상 없는 meta: $f" }
    }
}
$meta = @($meta | Sort-Object)

# 요약
$failed = ($testExit -ne 0) -or ($purity.Count -gt 0) -or ($meta.Count -gt 0)
$overall = if ($failed) { "실패" } else { "통과" }
$out = New-Object System.Collections.Generic.List[string]
$out.Add("## PR 검사: $overall")
function Add-Section([string]$name, [bool]$ok, [string]$suffix, [object[]]$detail) {
    $state = if ($ok) { "통과" } else { "실패" }
    $out.Add("- ${name}: $state$suffix")
    if (-not $ok) {
        foreach ($d in ($detail | Select-Object -First 20)) { $out.Add("  - ``$d``") }
        if ($detail.Count -gt 20) { $out.Add("  - 외 $($detail.Count - 20)건") }
    }
}
Add-Section "Core 테스트" ($testExit -eq 0) $counts $testDetail
Add-Section "Core 순수성" ($purity.Count -eq 0) "" $purity
Add-Section ".meta 짝" ($meta.Count -eq 0) "" $meta
[IO.File]::WriteAllLines($SummaryPath, $out, $utf8)
$out | ForEach-Object { Write-Host $_ }
if ($failed) { exit 1 }
exit 0
