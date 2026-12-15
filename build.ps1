# 샘 도구함 - 빌드 스크립트
# 사용법: 이 폴더에서 PowerShell을 열고  .\build.ps1
# 결과물: dist\SamDoguham.exe  (이 파일 하나만 배포하면 됩니다)
#
# 자기 업데이트 시험용:  .\build.ps1 -TestVersion 1.0.4
#   버전 숫자만 낮춘 exe를 dist\시험용 폴더에 만듭니다. 켜면 "새 버전" 알림 줄이 떠야 합니다. (배포 금지)

param([string]$TestVersion = "")

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

# dotnet 명령 찾기 (QR 바로가기와 같은 방식)
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe" }
if (-not (Test-Path $dotnet)) { throw ".NET SDK를 찾을 수 없습니다. https://dot.net 에서 SDK를 설치하세요." }

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$proj = Join-Path $root "src\SamDoguham\SamDoguham.csproj"
$out  = Join-Path $root "build-output"
$dist = Join-Path $root "dist"
$extra = @()
if ($TestVersion) {
    if ($TestVersion -notmatch '^\d+\.\d+\.\d+$') { throw "시험용 버전은 1.0.4 처럼 적어 주세요." }
    $out   = Join-Path $root "build-test"
    $dist  = Join-Path $root "dist\시험용"
    $extra = @("-p:Version=$TestVersion")
}

Write-Host "빌드 중..." -ForegroundColor Cyan
& $dotnet build $proj -c Release -o $out --nologo -v quiet @extra
if ($LASTEXITCODE -ne 0) { throw "빌드 실패 - 위에 나온 빨간 글씨(error)를 복사해서 Claude에게 보여 주세요." }

New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item (Join-Path $out "SamDoguham.exe") (Join-Path $dist "SamDoguham.exe") -Force

$exe = Join-Path $dist "SamDoguham.exe"
$ver = (Get-Item $exe).VersionInfo.FileVersion
Write-Host ("완료: {0}  (버전 {1}, {2:N0} KB)" -f $exe, $ver, ((Get-Item $exe).Length / 1KB)) -ForegroundColor Green
