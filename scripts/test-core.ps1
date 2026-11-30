# Core 규칙 빠른 검증 (Unity 불필요). 통과하면 종료 코드 0.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "Tools/CoreTests/DBV.Core.Tests.csproj"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error "dotnet SDK를 찾을 수 없습니다. .NET 10 SDK를 설치하세요."
    exit 2
}

dotnet test $proj --nologo --verbosity minimal
exit $LASTEXITCODE
