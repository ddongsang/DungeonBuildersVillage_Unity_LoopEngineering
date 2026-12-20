# AI 리뷰 코멘트 생성: 위험 점수(경로와 크기로 계산)와 AI 평가(환경 변수 RESULT)를 표로 만든다.
# Windows PowerShell 5.1과 pwsh에서 돈다. AI 결과가 없으면 "확인 못 함"으로 쓰고 초록으로 보이지 않게 한다.
param(
    [Parameter(Mandatory = $true)][string]$OutPath,
    [Parameter(Mandatory = $true)][string]$StatusPath,   # git diff -M --name-status
    [Parameter(Mandatory = $true)][string]$NumstatPath   # git diff -M --numstat
)
$ErrorActionPreference = "Stop"

# 점수 기준. 위에서부터 처음 맞는 것.
$highRules = [ordered]@{
    "검사 기준"        = "^(\.github|\.claude|scripts)/|^CLAUDE\.md$|^docs/design/"
    "설정"             = "\.asmdef$|^Packages/|^ProjectSettings/|^Tools/CoreTests/.*\.csproj$|(^|/)\.git(ignore|attributes)$"
    "외부 입력·솔버"   = "^Assets/Scripts/Core/Dungeon/(Solver/|Share/|Dungeon(Loader|Reader|Validator)\.cs|Edit/(ClearProof|DungeonSaver|DungeonStorage|PresetStorage)\.cs)|^Assets/Scripts/Core/Village/VillageSave\.cs"
    "경제 규칙"        = "^Assets/Scripts/Core/Economy/"
}
$lowRule = "^docs/|\.md$|^Assets/Tests/|^Assets/Art/|\.meta$"

$base = 0; $reason = "변경 없음"; $files = 0; $lines = 0
foreach ($row in (Get-Content $StatusPath -Encoding UTF8)) {
    if (-not $row) { continue }
    $cols = $row.Split("`t")
    $paths = @($cols | Select-Object -Skip 1)
    if ($paths[-1] -notmatch "\.meta$") { $files++ }
    foreach ($p in $paths) {
        $score = 32; $label = "코드·콘텐츠"
        if ($p -match $lowRule) { $score = 5; $label = "문서·테스트·아트" }
        foreach ($k in $highRules.Keys) { if ($p -match $highRules[$k]) { $score = 72; $label = $k; break } }
        if ($cols[0] -eq "D" -and $p -match "^Assets/Tests/.*\.cs$") { $score = 72; $label = "테스트 삭제" }
        if ($score -gt $base) { $base = $score; $reason = "$label 변경 ($p)" }
    }
}
foreach ($row in (Get-Content $NumstatPath -Encoding UTF8)) {
    $cols = "$row".Split("`t")
    # 바이너리는 "-"로 나온다. .meta는 크기에서 뺀다.
    if ($cols.Count -lt 3 -or $cols[0] -eq "-" -or $cols[2] -match "\.meta\}?$") { continue }
    $lines += [int]$cols[0] + [int]$cols[1]
}
$risk = $base
if ($lines -gt 200) { $risk += 12 }
if ($files -gt 10) { $risk += 10 }
$risk = [Math]::Min($risk, 100)
$riskLevel = if ($risk -ge 70) { 2 } elseif ($risk -ge 25) { 1 } else { 0 }

$icons = @("🟢", "🟠", "🔴")
$unknown = "⚪"
# 모델이 쓴 글과 파일 이름: @멘션 알림을 끊는다. 표 칸에서는 줄바꿈과 |도 없앤다.
function Protect-Text($value) { return ([string]$value).Replace("@", "@" + [char]0x200B) }
function Protect-Cell($value) { return (Protect-Text $value) -replace "\r?\n", " " -replace "\|", "\|" }
function Format-Item($f) {
    $where = Protect-Text $f.file
    if ($f.line) { $where = "${where}:$($f.line)" }
    $detail = (Protect-Text $f.detail).Replace("`n", "`n  ")
    return "- ``$where`` **$(Protect-Text $f.title)**`n  $detail"
}

$r = $null
try {
    $r = $env:RESULT | ConvertFrom-Json
    foreach ($name in "summary", "intent", "architecture", "tests", "findings") {
        if ($null -eq $r -or $null -eq $r.PSObject.Properties[$name]) { throw "$name 없음" }
    }
    foreach ($name in "intent", "architecture", "tests") {
        if (@("green", "orange", "red") -notcontains $r.$name.status) { throw "$name 상태가 틀림" }
    }
}
catch { $r = $null }

$rows = New-Object System.Collections.Generic.List[string]
$rows.Add("| 항목 | 상태 | 내용 |")
$rows.Add("|---|---|---|")
$rows.Add("| 위험도 | $($icons[$riskLevel]) $risk / 100 | $(Protect-Cell $reason), ${lines}줄, 파일 ${files}개 |")
$worst = $riskLevel
$titles = [ordered]@{ intent = "의도"; architecture = "구조"; tests = "테스트" }
$block = @(); $minor = @()
if ($r) {
    foreach ($name in $titles.Keys) {
        $level = [Array]::IndexOf(@("green", "orange", "red"), [string]$r.$name.status)
        $worst = [Math]::Max($worst, $level)
        $rows.Add("| $($titles[$name]) | $($icons[$level]) | $(Protect-Cell $r.$name.note) |")
    }
    $all = @($r.findings | Where-Object { $null -ne $_ })
    $block = @($all | Where-Object { $_.severity -eq "blocking" })
    $minor = @($all | Where-Object { $_.severity -ne "blocking" })
    $level = if ($block.Count -gt 0) { 2 } elseif ($minor.Count -gt 0) { 1 } else { 0 }
    $worst = [Math]::Max($worst, $level)
    $verdict = if ($block.Count -gt 0) { "머지 막을 문제 있음" } else { "머지 막을 문제 없음" }
    $rows.Add("| 발견 사항 | $($icons[$level]) | ${verdict}: 막는 문제 $($block.Count)건, 참고 $($minor.Count)건 |")
}
else {
    foreach ($name in $titles.Keys) { $rows.Add("| $($titles[$name]) | $unknown | 확인 못 함 |") }
    $rows.Add("| 발견 사항 | $unknown | 확인 못 함 |")
}

$out = New-Object System.Collections.Generic.List[string]
if ($r) {
    $out.Add("## AI 리뷰: $($icons[$worst])")
    $out.AddRange($rows)
    $out.Add("`n" + (Protect-Text $r.summary))
}
else {
    $out.Add("## AI 리뷰: $unknown 실행 실패")
    $out.AddRange($rows)
    $out.Add("`nAI 결과를 받지 못했습니다. 문제가 없다는 뜻이 아닙니다.")
}
if ($block.Count -gt 0) { $out.Add("`n### 막아야 할 문제"); foreach ($f in $block) { $out.Add((Format-Item $f)) } }
if ($minor.Count -gt 0) { $out.Add("`n### 참고"); foreach ($f in $minor) { $out.Add((Format-Item $f)) } }
[IO.File]::AppendAllText($OutPath, (($out -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
