// 한결 ↔ 내 구글 캘린더 바로 연동
// 이 코드는 내 구글 계정에서만 돌아가요. 아래 비밀 번호를 아는 한결만 쓸 수 있으니 남에게 보여 주지 마세요.
var TOKEN = '__TOKEN__';
var SCHOOL = '학사일정 (한결)';

function doPost(e) {
  var out;
  try {
    var q = JSON.parse(e.postData.contents);
    out = q.token === TOKEN ? run(q) : { ok: false, error: 'token' };
  } catch (err) {
    out = { ok: false, error: String((err && err.message) || err) };
  }
  return ContentService.createTextOutput(JSON.stringify(out)).setMimeType(ContentService.MimeType.JSON);
}

function run(q) {
  var cal = CalendarApp.getDefaultCalendar();
  if (q.action === 'ping') return { ok: true, name: cal.getName() };
  if (q.action === 'list') return { ok: true, events: cal.getEvents(day(q.from), day(q.to)).map(show) };
  var lock = LockService.getUserLock();
  lock.waitLock(20000);
  try {
    if (q.action === 'add') {
      var option = { description: q.memo || '' };
      if (q.allDay) cal.createAllDayEvent(q.title, day(q.date), option);
      else cal.createEvent(q.title, new Date(q.start), new Date(q.end), option);
      return { ok: true };
    }
    if (q.action === 'change' || q.action === 'remove') {
      var ev = cal.getEventById(q.id);
      if (!ev) return { ok: false, error: 'gone' };
      if (ev.isRecurringEvent()) return { ok: false, error: 'repeat' };
      if (q.action === 'remove') { ev.deleteEvent(); return { ok: true }; }
      ev.setTitle(q.title);
      ev.setDescription(q.memo || '');
      if (q.allDay) ev.setAllDayDate(day(q.date));
      else ev.setTime(new Date(q.start), new Date(q.end));
      return { ok: true };
    }
    if (q.action === 'school') return school(q.events);
    return { ok: false, error: 'unknown' };
  } finally {
    lock.releaseLock();
  }
}

// 학사일정은 따로 만든 캘린더에 넣어요. 이미 있는 것은 건너뛰어서 여러 번 눌러도 겹치지 않아요.
function school(events) {
  if (!events || !events.length) return { ok: true, added: 0, skipped: 0 };
  var found = CalendarApp.getCalendarsByName(SCHOOL);
  var cal = found.length ? found[0] : CalendarApp.createCalendar(SCHOOL);
  var days = events.map(function (x) { return x.date; }).sort();
  var end = day(days[days.length - 1]);
  end.setDate(end.getDate() + 1);
  var have = {};
  cal.getEvents(day(days[0]), end).forEach(function (ev) {
    if (ev.isAllDayEvent()) have[text(ev.getAllDayStartDate()) + '|' + ev.getTitle()] = true;
  });
  var added = 0, skipped = 0;
  events.forEach(function (x) {
    var key = x.date + '|' + x.title;
    if (have[key]) { skipped++; return; }
    cal.createAllDayEvent(x.title, day(x.date));
    have[key] = true;
    added++;
  });
  return { ok: true, added: added, skipped: skipped };
}

function show(ev) {
  var all = ev.isAllDayEvent();
  return {
    id: ev.getId(),
    title: ev.getTitle(),
    memo: ev.getDescription(),
    repeat: ev.isRecurringEvent(),
    allDay: all,
    start: all ? text(ev.getAllDayStartDate()) : ev.getStartTime().toISOString(),
    end: all ? text(ev.getAllDayEndDate()) : ev.getEndTime().toISOString()
  };
}

function day(s) {
  var p = s.split('-');
  return new Date(Number(p[0]), Number(p[1]) - 1, Number(p[2]));
}

function text(d) {
  return Utilities.formatDate(d, Session.getScriptTimeZone(), 'yyyy-MM-dd');
}
