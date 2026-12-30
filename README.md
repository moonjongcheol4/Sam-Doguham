# 한결

선생님이 만든 업무·수업 도구를 **한 화면에서 설치·업데이트·실행**하는 Windows 프로그램입니다.

- 타일을 누르면 실행, 처음이면 GitHub에서 받아 설치
- 새 버전이 올라오면 타일에 **업데이트 있음** 표시
- 한결 자신도 새 버전이 나오면 알림 줄에서 **[지금 업데이트]** 한 번으로 바꾸고 다시 켜기
- 타일을 오른쪽 클릭하면 **사용법**이 바로 열림 (한 번 본 설명서는 인터넷 없이도 보임)
- 켤 때마다(켜 둔 동안은 3시간마다) 새 버전을 저절로 확인. 업데이트가 있으면 **빨간 숫자**가 뜨고, 마우스를 올리면 목록이 나옴
- 설정에서 **윈도우를 켤 때 같이 켜기**를 고를 수 있음 (처음에는 꺼져 있음)
- **내 목록**: 자주 쓰는 사이트·파일·폴더를 직접 추가 (내 컴퓨터에만 저장)
- **내 수업 자료**: 폴더와 파일을 여러 개 연결하면(끌어다 놓기도 됨) HTML·PPT·PDF·한글 파일을 학년·단원 폴더별로 보여 주고 한 번 클릭으로 열기 (종류별로 골라 보기)
- **급식**: [급식] 단추에 마우스를 올리면 오늘 메뉴가 뜨고, 누르면 띄워 둘 수 있음 (나이스 인증키 필요)
- **학사일정**: 나이스 학사일정과 구글 캘린더를 한 달력에. 바로 연동하면 추가·수정·삭제가 폰에도 반영, 자동 새로고침 간격 선택
- **메모장**: 작은 창으로 띄워 두고 급한 일을 바로 적기 (투명도·크기 조절, 막대로 줄이기)
- **수업 도구**: 타이머, 뽑기(번호·이름·모둠, 구슬 경주 같은 놀이 세 가지)
- **확인증**: 명렬(구글 시트·엑셀)에서 학생을 골라 급식 우선 확인증, 외출증·조퇴증을 바로 인쇄. 학교 한글 양식(hwpx) 가져오기, 자주 쓰는 명단, 발급 기록 (이름과 기록은 이 컴퓨터에만 잠가서 저장)
- **학생 명단**: 전교생(구글 시트·엑셀), 우리 반, 동아리 명단을 한곳에. 하나만 넣어도 되고, 이름만 있어도 됨
- **빠른 학생 검색**: 어디서든 단축키(Ctrl + Shift + F)로 이름·초성·학번을 찾아 학년·반·번호까지 복사
- **일정 알림**: 오늘 일정 모아 보기, 시작하기 전 알림. 같은 화면을 TV에 비추는 중에는 모아 둠
- **알깨기**: 칭찬을 모아 반 전체가 알을 깨우고 동물을 키워 도감을 채우기. 학급별 저장, 보상 안내 (기록은 이 컴퓨터에만)
- **담임 도구**: 우리 반 명렬을 한 번 넣으면 자리 바꾸기와 폰 출석 앱에서 같이 쓰기. 전출·전입도 한 곳에서만 고침
- **설정**: 우리 학교 고르기, 글꼴 고르기(4가지), 아이콘 고르기(2가지), AI API 키를 한곳에 저장
- 받은 파일은 GitHub에 올라간 파일과 똑같은지 확인값(SHA-256)으로 검사한 뒤 설치

## 다운로드

[Releases](../../releases)에서 `SamDoguham.exe`를 받아 실행하세요. 설치 과정 없이 바로 켜집니다. (Windows 10/11)

처음 실행할 때 "Windows의 PC 보호" 창이 뜨면 **[추가 정보] → [실행]**을 누르세요. 개인이 만든 무료 프로그램이라 나오는 안내입니다.

## 새 도구 추가하기 (운영자용)

이 저장소의 `tools.json`에 한 줄을 추가하고 저장(커밋)하면, 모든 사람의 한결에 새 타일이 생깁니다. **런처를 다시 만들 필요가 없습니다.**

```json
{ "id": "newtool", "name": "새 도구", "title": "새 도구", "desc": "하는 일", "tab": "work", "kind": "app", "repo": "저장소이름", "color": "#2F6F5E", "icon": "T:새" }
```

| 항목 | 설명 |
|---|---|
| `id` | 영어 소문자. 한 번 정하면 바꾸지 않기 |
| `tab` | `work`(업무 도구), `lesson`(수업 도구), `homeroom`(담임 도구, 1.2.0부터) |
| `kind` | `app`(설치형), `web`(웹 주소), `soon`(준비 중) |
| `repo` | GitHub 저장소 이름 (`app`일 때) |
| `package` | 배포 파일이 zip이면 `"zip"` (기본은 exe) |
| `url` | 웹 주소 (`web`일 때, https://로 시작) |
| `icon` | `qr` `pdf` `chart` `check` `notebook` `flask` `folder` `web` `slides` 또는 `"T:글자"` |

`title`은 타일에 보이는 이름, `desc`는 그 아래 작은 글씨입니다. 이름을 바꾸고 싶으면 `title`만 고치면 됩니다 (`id`는 바꾸지 않기, `name`은 1.0.7 이하에서 보이는 이름).

새 도구의 그림은 `icon`에 적은 글자·그림으로 먼저 나옵니다. 아이콘 세트에 그림까지 넣으려면 `tools/icons.py`에 그림을, `tools/make_ico.py`의 `ID`에 도구 id를 더하고 `python make_ico.py ../src/SamDoguham`을 돌린 뒤 한결 새 버전을 냅니다.

**사용법 쓰기**: `help/도구id.md`를 만들거나 고치고 저장(커밋)하면 모든 사람의 [사용법]에 바로 나옵니다. 쓸 수 있는 줄은 `# 제목`, `## 소제목`, `1. 순서`, `- 목록`, `> 주의`, `[단추 이름](https://주소)`(한 줄에 하나), 그냥 글입니다.

**배포 규칙**
- Releases 태그는 `v1.2.0`처럼 올려 주세요. (숫자로 버전을 비교합니다)
- 배포 파일 이름은 **영어로**. GitHub가 한글 글자를 지워서 `default.exe`처럼 바뀝니다.
- 배포판에 exe(또는 zip)가 하나만 있으면 자동으로 찾습니다.
- 저장소는 **공개(Public)**여야 다른 사람이 받을 수 있습니다.

## 한결 새 버전 내기 (운영자용)

1. `src/SamDoguham/SamDoguham.csproj`의 `<Version>` 숫자를 올립니다. (예: 1.1.0 → 1.1.1)
2. `.\build.ps1`로 빌드합니다.
3. Releases에 **같은 숫자의 태그**(`v1.1.1`)로 `dist\SamDoguham.exe`를 올립니다. 파일 이름은 꼭 `SamDoguham.exe`.

숫자를 안 올린 exe를 배포하면, 받는 쪽 한결이 알아채고 업데이트를 멈춥니다.

## 직접 빌드하기

1. .NET SDK 설치 (QR 바로가기를 빌드했던 PC면 이미 있음)
2. 이 폴더에서 PowerShell을 열고 `.\build.ps1` 실행
3. `dist\SamDoguham.exe` 완성

## 내 자료가 저장되는 곳

`%LOCALAPPDATA%\SamDoguham\` — 내 설정(`settings.json`), API 키(`keys.json`), 마지막 도구 목록, 받은 사용법(`Help`), 설치한 도구(`Apps`). 런처 exe를 새 버전으로 바꿔도 그대로 남습니다.

API 키는 윈도우 암호화(DPAPI)로 잠가서 저장합니다. 이 컴퓨터의 같은 윈도우 사용자만 풀 수 있고, 다른 컴퓨터로 파일을 복사해도 열리지 않습니다. 키는 그 키를 발급한 회사에 연결을 확인할 때만 보냅니다.

## 다른 프로그램에서 API 키 같이 쓰기 (개발용)

`%LOCALAPPDATA%\SamDoguham\keys.json`의 `keys_enc`를 읽습니다. 값의 모양(`dpapi:` + base64)이 품의 도우미의 `keys_enc`와 같아서, 품의 도우미 `settings.py`의 `decrypt_key()`로 그대로 풀 수 있습니다. **읽기만 하고, 고치는 것은 한결에 맡깁니다.**

| 이름 | 회사 |
|---|---|
| `gemini` `groq` `mistral` `openrouter` `anthropic` `openai` | AI 회사 (품의 도우미와 같은 이름) |
| `neis` | 나이스 교육정보 개방 포털 인증키 |

우리 학교는 `settings.json`의 `School`에 있습니다. (`OfficeCode` 교육청 코드, `Code` 학교 코드, `Name` 이름)

## 다른 프로그램이 글꼴·아이콘 따라 하기 (개발용)

고른 글꼴과 아이콘은 `%LOCALAPPDATA%\SamDoguham\theme.json`에 있습니다. 켤 때 한 번 읽어서 쓰고, 파일이 없으면(한결을 안 쓰는 사람) 원래 글꼴을 씁니다.

```json
{ "schemaVersion": 1, "font": "pretendard", "fontFile": "…\\Fonts\\Pretendard-Regular.ttf", "fontFileBold": "…\\Fonts\\Pretendard-Bold.ttf",
  "icons": "object", "iconFolder": "…\\Icons\\object" }
```

`font`는 `pretendard` `nanumgothic` `gowundodum` `jua` 중 하나, `fontFileBold`는 굵은 글꼴이 없으면 빈 글자입니다.
- Python(PySide6): `QFontDatabase.addApplicationFont(fontFile)`
- C#: `PrivateFontCollection.AddFontFile(fontFile)`

`icons`는 `object`(실제 물건, 기본) 또는 `friend`(표정 있는 친구들)입니다. `iconFolder` 안의 `도구id.ico`(`qr` `pdf` `neis` `pumui` `hangul` `attendance` `odab` `science`)를 창 아이콘으로 씁니다. 1.0.6 이하가 만든 theme.json에는 두 칸이 없으니, 없으면 원래 아이콘을 씁니다.
- Python(PySide6): `app.setWindowIcon(QIcon(iconFolder + "/pumui.ico"))`
- C#: `form.Icon = new Icon(Path.Combine(iconFolder, "qr.ico"))`

**나이스 인증키는 프로그램이나 저장소에 넣어 배포하지 않습니다.** 포털 이용약관상 남에게 주거나 같이 쓸 수 없어서, 쓰는 사람이 각자 받아 설정에 넣습니다.

## 학생 정보는 어디에 있나요?

- **우리 반 명렬**은 각자 컴퓨터에만 저장합니다. 연락처가 든 파일(`class.dat`)은 윈도우 계정 암호로 잠급니다. 자리 바꾸기 화면이 읽는 파일(`class.js`)에는 번호와 이름만 있습니다.
- **폰 출석 앱**에는 QR로 명렬을 옮깁니다. QR은 화면에만 뜨고 인터넷으로 보내지 않습니다.
- **폰 출결을 컴퓨터와 이으면** 번호·구분·날짜·시간·교시만 암호로 잠가 우체통(운영자의 Firebase, 싱가포르)에 잠깐 넣었다가 꺼내면서 지웁니다. 열쇠는 그 폰과 그 컴퓨터에만 있어서 운영자도 읽을 수 없습니다. 이름·사유·연락처는 보내지 않습니다. 우체통 규칙은 `mailbox/rules.json`에 있습니다.
- 잇기는 쓰고 싶을 때만 합니다. 학교에서 쓰기 전에 개인정보 담당 선생님께 확인하세요.

## 라이선스

MIT License. 글꼴 [프리텐다드](https://github.com/orioncactus/pretendard), [나눔고딕](https://fonts.google.com/specimen/Nanum+Gothic), [고운돋움](https://fonts.google.com/specimen/Gowun+Dodum), [주아체](https://fonts.google.com/specimen/Jua)는 모두 SIL Open Font License 1.1을 따릅니다 (`src/SamDoguham/Assets/OFL*.txt`).
