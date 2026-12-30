using System;
using System.Collections.Generic;

namespace SamDoguham
{
    // ─────────────────────────────────────────────────────────────
    // 데이터 모양(설계도) 모음. JSON 파일과 1:1로 대응한다.
    // 속성 이름은 tools.json의 키와 같다 (대소문자는 구분하지 않음).
    // ─────────────────────────────────────────────────────────────

    /// <summary>tools.json 전체</summary>
    public class Catalog
    {
        public int SchemaVersion { get; set; }
        public List<ToolSpec> Tools { get; set; } = new List<ToolSpec>();
    }

    /// <summary>tools.json 안의 도구 하나</summary>
    public class ToolSpec
    {
        public string Id { get; set; }        // 영어 소문자 이름 (한 번 정하면 바꾸지 않기)
        public string Name { get; set; }      // 예전 이름 (1.0.7 이하에서 보이는 이름)
        public string Title { get; set; }     // 화면에 보이는 이름 (1.1.0부터, 비우면 Name)
        public string Desc { get; set; }      // 하는 일 (타일의 이름 아래 작은 글씨)
        public string Tab { get; set; }       // "work"(업무 도구), "lesson"(수업 도구), "homeroom"(담임 도구, 1.2.0부터)
        public string Kind { get; set; }      // "app"(설치형), "web"(웹), "soon"(준비 중)
        public string Repo { get; set; }      // GitHub 저장소 이름 (app일 때)
        public string Asset { get; set; }     // 배포 파일 이름을 꼭 집어야 할 때만 (보통 비워 둠)
        public string Package { get; set; }   // "exe"(기본) 또는 "zip"
        public string Exe { get; set; }       // zip 안의 실행 파일 경로 (비우면 자동으로 찾음)
        public string Url { get; set; }       // 웹 주소 (web일 때)
        public string Color { get; set; }     // 아이콘 바탕색 "#RRGGBB"
        public string Icon { get; set; }      // 그림 이름, 또는 "T:품"처럼 글자 한 자

        public string Label() => string.IsNullOrWhiteSpace(Title) ? Name : Title;
        public bool IsZip() => string.Equals(Package, "zip", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>각자 컴퓨터에만 저장되는 내 설정</summary>
    public class UserSettings
    {
        public List<string> Hidden { get; set; } = new List<string>();     // 숨긴 공식 도구 id
        public List<string> Order { get; set; } = new List<string>();      // 공식 도구 순서
        public List<Shortcut> Shortcuts { get; set; } = new List<Shortcut>(); // 내 목록
        public string LessonFolder { get; set; } = "";                     // 예전(1.0.7 이하) 수업 자료 폴더. 읽을 때 LessonItems로 옮긴다
        public List<string> LessonItems { get; set; } = new List<string>(); // 연결한 수업 자료 (폴더와 파일 여러 개)
        public List<string> LessonHidden { get; set; } = new List<string>(); // 연결한 폴더 안에서 화면에만 안 보이게 뺀 것
        public Dictionary<string, string> TabOf { get; set; } = new Dictionary<string, string>();  // 내가 옮긴 탭 (도구 id → 탭 id)
        public List<TabDef> Tabs { get; set; } = new List<TabDef>();       // 내 탭 목록 (순서·이름)
        public bool CalendarTab { get; set; }
        public bool CalendarHideMine { get; set; }                         // 학사일정 탭에서 내 일정 숨기기 (교실 화면용)
        public int CalendarRefreshMinutes { get; set; } = 5;               // 학사일정 자동 새로고침 간격 (0 = 끔)
        public bool AlarmOn { get; set; } = true;                          // 일정 알림 (이 컴퓨터만)
        public bool AlarmMorning { get; set; } = true;                     // 처음 켰을 때 오늘 일정 모아 보기
        public int AlarmBefore { get; set; } = 10;                         // 시작하기 몇 분 전에 알릴지
        public bool AlarmQuiet { get; set; } = true;                       // 교실 화면에 비추는 중에는 모아 두기
        public int NameKey { get; set; }                                   // 빠른 학생 검색 단축키 (HotKey.Names의 순서)
        public int NameShape { get; set; }                                 // 빠른 학생 검색에서 복사할 모양 (NameSearch.Shapes의 순서)
        public bool HomeroomTab { get; set; }                              // "담임 도구" 탭을 한 번 만들어 줬는지 (지우면 다시 안 만든다)
        public string LessonTab { get; set; } = "lesson";                   // "내 수업 자료"를 보여 줄 탭
        public Dictionary<string, string> NameOf { get; set; } = new Dictionary<string, string>(); // 내가 바꾼 이름 (id → 이름)
        public bool NoRoster { get; set; }                                 // 명렬 없이 쓰기로 했는지 (담임이 아닌 선생님). 명렬을 넣으면 꺼진다
        public School School { get; set; }                                 // 우리 학교 (안 골랐으면 null)
    }

    /// <summary>나이스에서 고른 학교. 급식·학사일정은 교육청 코드 + 학교 코드로 찾는다.</summary>
    public class School
    {
        public string OfficeCode { get; set; }  // 교육청 코드 (예: B10)
        public string Code { get; set; }        // 학교 코드 (예: 7130170)
        public string Name { get; set; }
        public string Kind { get; set; }        // 초등학교, 중학교, 고등학교 …
        public string Region { get; set; }
        public string Address { get; set; }

        public bool IsValid() => !string.IsNullOrEmpty(OfficeCode) && !string.IsNullOrEmpty(Code) && !string.IsNullOrEmpty(Name);
    }

    /// <summary>탭 하나 (이름은 마음대로 바꿀 수 있음)</summary>
    public class TabDef
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>내가 추가한 바로가기 하나</summary>
    public class Shortcut
    {
        public string Tab { get; set; }      // 어느 탭에 있는지 (비어 있으면 "내 목록")
        public string Name { get; set; }
        public string Target { get; set; }   // https:// 주소 또는 내 컴퓨터의 파일·폴더
        public string Color { get; set; }
    }

    /// <summary>설치 기록 (도구 폴더의 installed.json)</summary>
    public class Installed
    {
        public string Repo { get; set; }
        public string Tag { get; set; }       // 예: v1.2.0
        public string ExePath { get; set; }   // 도구 폴더 기준 실행 파일 위치
        public string InstalledAt { get; set; }
    }

    /// <summary>GitHub에서 확인한 최신 배포판 정보</summary>
    public class PackageInfo
    {
        public string Tag { get; set; }
        public string AssetName { get; set; }
        public string Url { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
    }

    /// <summary>
    /// 버전 확인 결과를 몇 시간 저장해 두는 파일.
    /// 학교 PC들은 인터넷 주소 하나를 같이 쓰기 때문에, 켤 때마다 GitHub에 물어보면
    /// GitHub 확인 한도(1시간 60번)에 금방 걸린다. 그래서 결과를 저장해 두고 다시 쓴다.
    /// </summary>
    public class ReleaseCache
    {
        public string CheckedAt { get; set; }
        public Dictionary<string, PackageInfo> Packages { get; set; } = new Dictionary<string, PackageInfo>();
        public Dictionary<string, string> Errors { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>화면에 보여 줄 메시지용 오류</summary>
    public class ToolboxException : Exception
    {
        public ToolboxException(string message) : base(message) { }
    }
}
