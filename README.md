# 샘 도구함

선생님이 만든 업무·수업 도구를 **한 화면에서 설치·업데이트·실행**하는 Windows 프로그램입니다.

- 타일을 누르면 실행, 처음이면 GitHub에서 받아 설치
- 새 버전이 올라오면 타일에 **업데이트 있음** 표시
- 샘 도구함 자신도 새 버전이 나오면 알림 줄에서 **[지금 업데이트]** 한 번으로 바꾸고 다시 켜기
- **내 목록**: 자주 쓰는 사이트·파일·폴더를 직접 추가 (내 컴퓨터에만 저장)
- **내 수업 자료**: HTML 수업 자료 폴더를 연결하면 학년·단원 폴더별로 보여 주고 한 번 클릭으로 열기
- 받은 파일은 GitHub에 올라간 파일과 똑같은지 확인값(SHA-256)으로 검사한 뒤 설치

## 다운로드

[Releases](../../releases)에서 `SamDoguham.exe`를 받아 실행하세요. 설치 과정 없이 바로 켜집니다. (Windows 10/11)

처음 실행할 때 "Windows의 PC 보호" 창이 뜨면 **[추가 정보] → [실행]**을 누르세요. 개인이 만든 무료 프로그램이라 나오는 안내입니다.

## 새 도구 추가하기 (운영자용)

이 저장소의 `tools.json`에 한 줄을 추가하고 저장(커밋)하면, 모든 사람의 샘 도구함에 새 타일이 생깁니다. **런처를 다시 만들 필요가 없습니다.**

```json
{ "id": "newtool", "name": "새 도구", "desc": "짧은 설명", "tab": "work", "kind": "app", "repo": "저장소이름", "color": "#2F6F5E", "icon": "T:새" }
```

| 항목 | 설명 |
|---|---|
| `id` | 영어 소문자. 한 번 정하면 바꾸지 않기 |
| `tab` | `work`(업무 도구) 또는 `lesson`(수업 도구) |
| `kind` | `app`(설치형), `web`(웹 주소), `soon`(준비 중) |
| `repo` | GitHub 저장소 이름 (`app`일 때) |
| `package` | 배포 파일이 zip이면 `"zip"` (기본은 exe) |
| `url` | 웹 주소 (`web`일 때, https://로 시작) |
| `icon` | `qr` `pdf` `chart` `check` `notebook` `flask` `folder` `web` `slides` 또는 `"T:글자"` |

**배포 규칙**
- Releases 태그는 `v1.2.0`처럼 올려 주세요. (숫자로 버전을 비교합니다)
- 배포 파일 이름은 **영어로**. GitHub가 한글 글자를 지워서 `default.exe`처럼 바뀝니다.
- 배포판에 exe(또는 zip)가 하나만 있으면 자동으로 찾습니다.
- 저장소는 **공개(Public)**여야 다른 사람이 받을 수 있습니다.

## 샘 도구함 새 버전 내기 (운영자용)

1. `src/SamDoguham/SamDoguham.csproj`의 `<Version>` 숫자를 올립니다. (예: 1.0.5 → 1.0.6)
2. `.\build.ps1`로 빌드합니다.
3. Releases에 **같은 숫자의 태그**(`v1.0.6`)로 `dist\SamDoguham.exe`를 올립니다. 파일 이름은 꼭 `SamDoguham.exe`.

숫자를 안 올린 exe를 배포하면, 받는 쪽 샘 도구함이 알아채고 업데이트를 멈춥니다.

## 직접 빌드하기

1. .NET SDK 설치 (QR 바로가기를 빌드했던 PC면 이미 있음)
2. 이 폴더에서 PowerShell을 열고 `.\build.ps1` 실행
3. `dist\SamDoguham.exe` 완성

## 내 자료가 저장되는 곳

`%LOCALAPPDATA%\SamDoguham\` — 내 설정, 마지막 도구 목록, 설치한 도구(`Apps`). 런처 exe를 새 버전으로 바꿔도 그대로 남습니다.

## 라이선스

MIT License. 글꼴 [주아체(Jua)](https://fonts.google.com/specimen/Jua)는 SIL Open Font License 1.1을 따릅니다 (`src/SamDoguham/Assets/OFL.txt`).
