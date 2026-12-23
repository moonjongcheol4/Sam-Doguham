# 알깨기를 한결에 합치기

가지 `try-egg`는 `try-1.5.0`(748e8f8) 위에 커밋 하나로 올렸다. 버전 숫자는 바꾸지 않았다.

## 합치는 법
`try-1.5.0`에서 `git merge try-egg` (또는 이 가지의 커밋을 cherry-pick).
`icons.zip`이 양쪽에서 바뀌었으면 `tools/icons.py`를 합친 뒤 `tools/make_ico.py`를 다시 돌린다.

## 바뀐 곳
- `tools-html/egg/` 화면 (외부 주소 없음, CSP로 막음, 글꼴은 한결 것을 사용)
- `src/SamDoguham/EggBook.cs` 기록 저장 (학급마다 파일 하나, 바로 전 기록은 .bak)
- `PhotoServer.cs` `/egg/` 화면과 `/api/egg` 주소, `StartEgg()`. 서버와 열쇠는 사진관과 같이 쓴다
- `MainForm.cs` 타일(수업 도구 탭)과 `ShowEgg`
- `SamDoguham.csproj`, `icons.zip`, `tools/icons.py`, `tools/make_ico.py`, `help/egg.md`, `README.md`

## 저장
`%LOCALAPPDATA%\SamDoguham\Egg\classes\번호.json`, `Egg\settings.json`
학생 이름은 없다. 학급 이름, 키운 동물, 칭찬·주의 횟수, 보상 목록만 있다.
한결 컴퓨터 동기화(2단계)를 만들 때 이 폴더를 함께 맞추면 된다. 학급마다 `at`(고친 시각)과 `gone`(지움 표시)이 있어
새로 고친 쪽을 받으면 되고, 양쪽이 다 바뀌었으면 `pr`(칭찬 수)이 많은 쪽을 고른다 (`store.js`의 `merge`와 같은 규칙).

## 확인한 것
- 전체 소스를 Roslyn 컴파일러로 묶어 보았고, 서버는 리눅스 Mono에서 켜서 화면을 눌러 보았다
- 열쇠 없음·틀린 열쇠·다른 Host·경로 바꾸기·깨진 내용·너무 큰 내용은 거절
- 한결이 꺼진 사이의 칭찬은 다시 열면 이어서 저장

## 아직 확인하지 못한 것 (윈도우에서)
- `.\build.ps1` 빌드, 타일과 아이콘 모양, 엣지 앱 창으로 열리는지, 교실 화면에서 움직임이 매끄러운지
