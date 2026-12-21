/**
 * 한결 사진관 — 우리 반·수업용.
 *
 * 선생님 화면: 활동 목록 → 활동 설정(목적·미션·프레임·테마) → 앨범
 * 촬영 화면 : 테마 선택 → 안내 → 촬영(미션) → 사진 고르기 → 보정 → "선생님께 전달됐어요"
 *
 * 사진은 한결(이 컴퓨터 안의 사진관)로만 보내고, 한결이 '사진\한결 사진관\활동 이름'에 저장한다.
 * 학생에게 주는 QR은 없다 — 사진을 나눌지는 선생님이 정한다.
 */
import { CONFIG } from './config.js';
import { deriveSchoolPalette } from './palette.js';
import { buildThemes, getTheme } from './themes.js';
import { FILTERS, DEFAULT_FILTER } from './filters.js';
import { renderStrip, encodeJpeg, getGeometry } from './compositor.js';
import { Camera, describeCameraError, openCamera, listCameras, chosenCamera, chooseCamera } from './camera.js';
import { StickerLayer } from './stickers.js';
import { PURPOSES, getPurpose, COLORS } from './purposes.js';
import { api, hasKey } from './api.js';

const ALL_THEME_IDS = ['heritage', 'youth', 'symbol', 'space'];
const MISSION_SHOTS = 2;   // 미션 하나에 찍는 장수

/* ── DOM ───────────────────────────────────── */
const $ = (id) => document.getElementById(id);
const el = {
  screens: [...document.querySelectorAll('.screen')],

  // 선생님: 목록
  activityList: $('activity-list'),
  activityEmpty: $('activity-empty'),
  folderNote: $('folder-note'),
  btnNew: $('btn-new'),
  btnNewEmpty: $('btn-new-empty'),
  camStatus: $('cam-status'),
  camSelect: $('cam-select'),
  btnCam: $('btn-cam'),
  camVideo: $('cam-video'),

  // 선생님: 설정
  formEyebrow: $('form-eyebrow'),
  fName: $('f-name'),
  fDate: $('f-date'),
  fPurposes: $('f-purposes'),
  fMissions: $('f-missions'),
  fTitle: $('f-title'),
  fSub: $('f-sub'),
  fColors: $('f-colors'),
  fLogo: $('f-logo'),
  fLogoImg: $('f-logo-img'),
  fLogoClear: $('f-logo-clear'),
  fThemes: $('f-themes'),
  btnFormCancel: $('btn-form-cancel'),
  btnFormDelete: $('btn-form-delete'),
  btnFormSave: $('btn-form-save'),

  // 선생님: 앨범
  albumEyebrow: $('album-eyebrow'),
  albumTitle: $('album-title'),
  albumLead: $('album-lead'),
  albumGrid: $('album-grid'),
  albumEmpty: $('album-empty'),
  btnAlbumBack: $('btn-album-back'),
  btnAlbumFolder: $('btn-album-folder'),
  btnAlbumShoot: $('btn-album-shoot'),
  viewer: $('viewer'),
  viewerImg: $('viewer-img'),
  viewerName: $('viewer-name'),
  viewerDelete: $('viewer-delete'),
  viewerClose: $('viewer-close'),

  // 촬영
  brandLogo: $('brand-logo'),
  brandEyebrow: $('brand-eyebrow'),
  brandTitle: $('brand-title'),
  btnTeacher: $('btn-teacher'),
  startLead: $('start-lead'),
  themeList: $('theme-list'),
  btnStart: $('btn-start'),
  noticeMission: $('notice-mission'),
  btnNoticeBack: $('btn-notice-back'),
  btnNoticeOk: $('btn-notice-ok'),

  mission: $('mission'),
  missionNo: $('mission-no'),
  missionText: $('mission-text'),
  video: $('video'),
  count: $('count'),
  flash: $('flash'),
  shotCounter: $('shot-counter'),
  shotDots: $('shot-dots'),
  captureHint: $('capture-hint'),
  cameraError: $('camera-error'),
  cameraErrorText: $('camera-error-text'),
  btnCameraRetry: $('btn-camera-retry'),
  btnCameraHome: $('btn-camera-home'),

  selectTimer: $('select-timer'),
  selectLead: $('select-lead'),
  selectNote: $('select-note'),
  shotGrid: $('shot-grid'),
  stripCanvas: $('strip-canvas'),
  slotRow: $('slot-row'),
  slotsCount: $('slots-count'),
  btnToEdit: $('btn-to-edit'),

  preview: $('preview'),
  filterList: $('filter-list'),
  editThemeName: $('edit-theme-name'),
  btnBackSelect: $('btn-back-select'),
  btnFinish: $('btn-finish'),

  resultThumb: $('result-thumb'),
  btnRestart: $('btn-restart'),
  restartCount: $('restart-count'),

  overlay: $('overlay'),
  overlayText: $('overlay-text'),
  toast: $('toast'),
};

/* ── 상태 ──────────────────────────────────── */
const app = {
  info: { school: null, folder: '' },
  /** @type {{count:number, data:object}[]} */
  activities: [],
  /** 설정 화면에서 고치는 중인 활동 */
  draft: null,
  /** 앨범을 보고 있는 활동 */
  albumActivity: null,
  albumUrls: [],
  viewing: null,
};

const state = {
  activity: null,
  logoImage: null,
  themes: [],
  themeId: null,
  filterId: DEFAULT_FILTER,
  missions: [],
  shotCount: CONFIG.SHOT_COUNT,
  /** @type {{canvas:HTMLCanvasElement, thumb:string}[]} */
  shots: [],
  /** 자리(위→아래)마다 고른 사진 번호. 미션이 있으면 자리 i 에는 i번 미션 사진만 들어간다 */
  picked: [],
  finalCanvas: null,
};

const camera = new Camera(el.video);
const timers = new Set();

/* ── 유틸 ──────────────────────────────────── */
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
function track(id) { timers.add(id); return id; }
function clearTimers() {
  timers.forEach((id) => { clearTimeout(id); clearInterval(id); });
  timers.clear();
}

function show(name) {
  el.screens.forEach((s) => s.classList.toggle('is-active', s.id === `screen-${name}`));
  const teacher = $(`screen-${name}`)?.classList.contains('t-screen');
  document.body.classList.toggle('is-teacher', !!teacher);
  document.body.classList.toggle('is-kiosk', !teacher);
}

function overlay(text) {
  if (text) { el.overlayText.textContent = text; el.overlay.hidden = false; }
  else el.overlay.hidden = true;
}

let toastId = null;
function toast(message) {
  el.toast.textContent = message;
  el.toast.hidden = false;
  clearTimeout(toastId);
  toastId = setTimeout(() => { el.toast.hidden = true; }, 4200);
}

function loadImage(src) {
  return new Promise((resolve, reject) => {
    const img = new Image();
    img.onload = () => resolve(img);
    img.onerror = () => reject(new Error('이미지를 불러오지 못했습니다.'));
    img.src = src;
  });
}

async function waitForFonts() {
  if (!document.fonts) return;
  await Promise.race([document.fonts.ready, sleep(2500)]);
}

function today() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** 2026-12-21 → 2026.12.21 */
const dotDate = (iso) => (iso || '').replaceAll('-', '.');

function newId() {
  const bytes = crypto.getRandomValues(new Uint8Array(8));
  return [...bytes].map((b) => b.toString(36).padStart(2, '0')).join('').slice(0, 12);
}

/** 미션 칸 4개 중 쓴 것만. 하나라도 썼으면 빈 칸은 '자유 포즈'로 채운다 */
function missionsOf(activity) {
  const list = (activity.missions || []).map((m) => (m || '').trim());
  if (!list.some(Boolean)) return [];
  return Array.from({ length: CONFIG.PICK_COUNT }, (_, i) => list[i] || '자유 포즈');
}

/** 활동 하나로 테마(색·문구가 들어간 프레임)를 만든다 */
function themesFor(activity) {
  const palette = deriveSchoolPalette(activity.color || COLORS[0].hex);
  const event = {
    date: dotDate(activity.date),
    title: (activity.title || '').trim() || activity.name || '우리 반 사진',
    school: (activity.sub || '').trim(),
  };
  return buildThemes({ palette, event, shortName: '' });
}

/** 테마 미리보기에 넣을 가상의 사진 */
function samplePhoto(index) {
  const c = document.createElement('canvas');
  c.width = 320; c.height = 240;
  const ctx = c.getContext('2d');
  const tints = [['#9fb0c9', '#5d6c86'], ['#c9b39f', '#87715d'], ['#a7c2b6', '#5f8074'], ['#c3a9bd', '#7b6073']];
  const [a, b] = tints[index % tints.length];
  const grd = ctx.createLinearGradient(0, 0, c.width, c.height);
  grd.addColorStop(0, a);
  grd.addColorStop(1, b);
  ctx.fillStyle = grd;
  ctx.fillRect(0, 0, c.width, c.height);
  ctx.fillStyle = 'rgba(255,255,255,.22)';
  ctx.beginPath();
  ctx.arc(c.width / 2, c.height * 0.42, 44, 0, Math.PI * 2);
  ctx.fill();
  ctx.beginPath();
  ctx.ellipse(c.width / 2, c.height * 1.05, 92, 62, 0, Math.PI, Math.PI * 2);
  ctx.fill();
  return c;
}
const SAMPLES = [0, 1, 2, 3].map(samplePhoto);

/* ════════════════════════════════════════════
   선생님 화면
   ════════════════════════════════════════════ */

/* ── T1. 활동 목록 ─────────────────────────── */

async function goHome() {
  clearTimers();
  camera.stop();
  stopCamPreview();
  if (document.fullscreenElement) document.exitFullscreen?.().catch(() => {});
  show('home');
  try {
    app.activities = await api.list();
  } catch (err) {
    toast(err.message);
    app.activities = [];
  }
  app.activities.sort((a, b) => (b.data.date || '').localeCompare(a.data.date || '') || (b.data.createdAt || 0) - (a.data.createdAt || 0));
  renderActivityList();
}

function renderActivityList() {
  el.activityList.innerHTML = '';
  el.activityEmpty.hidden = app.activities.length > 0;

  for (const { count, data } of app.activities) {
    const card = document.createElement('article');
    card.className = 't-card';

    const swatch = document.createElement('div');
    swatch.className = 't-card__swatch';
    swatch.style.background = data.color || COLORS[0].hex;
    if (data.logo) {
      const img = document.createElement('img');
      img.src = data.logo;
      img.alt = '';
      swatch.appendChild(img);
    }

    const body = document.createElement('div');
    body.className = 't-card__body';
    const name = document.createElement('h2');
    name.textContent = data.name || '(이름 없음)';
    const meta = document.createElement('p');
    const missions = missionsOf(data);
    meta.textContent = [dotDate(data.date), getPurpose(data.purpose).name, missions.length ? `미션 ${missions.length}개` : '미션 없음', `사진 ${count}장`].join(' · ');
    body.append(name, meta);

    const actions = document.createElement('div');
    actions.className = 't-row';
    const mk = (label, cls, fn) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = `t-btn ${cls}`;
      b.textContent = label;
      b.addEventListener('click', fn);
      return b;
    };
    actions.append(
      mk('고치기', 't-btn--small', () => { stopCamPreview(); openForm(data); }),
      mk(`앨범 (${count})`, 't-btn--small', () => { stopCamPreview(); openAlbum(data); }),
      mk('촬영 시작', 't-btn--primary', () => startBooth(data)),
    );

    card.append(swatch, body, actions);
    el.activityList.appendChild(card);
  }

  el.folderNote.textContent = app.info.folder ? `사진 저장 위치: ${app.info.folder}` : '';
}

/* ── 카메라 확인 (선생님 화면) ──────────────── */

let camPreview = null;

function stopCamPreview() {
  camPreview?.getTracks().forEach((t) => t.stop());
  camPreview = null;
  el.camVideo.srcObject = null;
  el.camVideo.hidden = true;
  el.btnCam.textContent = '카메라 켜 보기';
}

async function startCamPreview(deviceId = chosenCamera()) {
  stopCamPreview();
  el.camStatus.textContent = '카메라를 켜는 중… (처음이면 위쪽에 뜨는 창에서 [허용]을 눌러 주세요)';
  try {
    camPreview = await openCamera(deviceId);
  } catch (err) {
    el.camStatus.textContent = describeCameraError(err);
    return;
  }
  el.camVideo.srcObject = camPreview;
  el.camVideo.hidden = false;
  el.btnCam.textContent = '끄기';

  // 권한을 받은 뒤라 카메라 이름이 보인다
  const using = camPreview.getVideoTracks()[0];
  const usingId = using?.getSettings().deviceId || '';
  const cams = await listCameras().catch(() => []);
  el.camSelect.innerHTML = '';
  cams.forEach((cam, i) => {
    const o = document.createElement('option');
    o.value = cam.deviceId;
    o.textContent = cam.label || `카메라 ${i + 1}`;
    el.camSelect.appendChild(o);
  });
  el.camSelect.value = usingId;
  el.camSelect.hidden = cams.length < 2;
  const s = using?.getSettings() || {};
  el.camStatus.textContent = `지금 쓰는 카메라: ${using?.label || '기본 카메라'}${s.width ? ` (${s.width}×${s.height})` : ''}`
    + (cams.length > 1 ? ' · 다른 카메라는 옆 목록에서 고르세요.' : '');
}

/* ── T2. 활동 설정 ─────────────────────────── */

function blankActivity() {
  const purpose = PURPOSES[0];
  return {
    id: newId(),
    name: '',
    date: today(),
    purpose: purpose.id,
    missions: [...purpose.missions],
    title: purpose.title,
    sub: app.info.school || '',
    color: COLORS[0].hex,
    logo: null,
    themes: [...ALL_THEME_IDS],
    createdAt: Date.now(),
    isNew: true,
  };
}

function openForm(activity) {
  app.draft = activity ? { ...activity, missions: [...(activity.missions || [])], themes: [...(activity.themes || ALL_THEME_IDS)] } : blankActivity();
  const d = app.draft;
  el.formEyebrow.textContent = d.isNew ? '새 활동' : '활동 고치기';
  el.btnFormDelete.hidden = !!d.isNew;
  el.fName.value = d.name;
  el.fDate.value = d.date || today();
  el.fTitle.value = d.title || '';
  el.fSub.value = d.sub || '';
  buildPurposeButtons();
  buildMissionInputs();
  buildColorButtons();
  syncLogo();
  show('form');
  renderFormThemes();
  el.fName.focus();
}

function buildPurposeButtons() {
  el.fPurposes.innerHTML = '';
  for (const p of PURPOSES) {
    const b = document.createElement('button');
    b.type = 'button';
    b.className = 't-chip';
    b.setAttribute('role', 'radio');
    b.setAttribute('aria-checked', String(app.draft.purpose === p.id));
    b.innerHTML = '<strong></strong><small></small>';
    b.querySelector('strong').textContent = p.name;
    b.querySelector('small').textContent = p.hint;
    b.addEventListener('click', () => choosePurpose(p));
    el.fPurposes.appendChild(b);
  }
}

/** 목적을 바꾸면 미션과 큰 문구를 그 목적의 예시로 바꾼다 (이미 쓴 내용이 예시와 다르면 묻는다) */
function choosePurpose(p) {
  const d = app.draft;
  readForm();
  const old = getPurpose(d.purpose);
  const edited = d.missions.some((m, i) => (m || '') !== (old.missions[i] || '')) || (d.title || '') !== (old.title || '');
  if (edited && p.id !== d.purpose && !confirm('미션과 큰 문구를 이 목적의 예시로 바꿀까요?\n(지금 쓴 내용은 지워져요)')) {
    d.purpose = p.id;
  } else {
    d.purpose = p.id;
    d.missions = [...p.missions];
    d.title = p.title;
    el.fTitle.value = d.title;
    buildMissionInputs();
  }
  buildPurposeButtons();
  renderFormThemes();
}

function buildMissionInputs() {
  el.fMissions.innerHTML = '';
  for (let i = 0; i < CONFIG.PICK_COUNT; i++) {
    const li = document.createElement('li');
    const input = document.createElement('input');
    input.type = 'text';
    input.maxLength = 30;
    input.placeholder = i === 0 ? '예: 모둠 구호 외치기' : '';
    input.value = app.draft.missions[i] || '';
    input.dataset.index = String(i);
    li.appendChild(input);
    el.fMissions.appendChild(li);
  }
}

function buildColorButtons() {
  el.fColors.innerHTML = '';
  for (const c of COLORS) {
    const b = document.createElement('button');
    b.type = 'button';
    b.className = 't-color';
    b.style.background = c.hex;
    b.title = c.name;
    b.setAttribute('aria-label', c.name);
    b.setAttribute('role', 'radio');
    b.setAttribute('aria-checked', String(app.draft.color === c.hex));
    b.addEventListener('click', () => {
      app.draft.color = c.hex;
      buildColorButtons();
      renderFormThemes();
    });
    el.fColors.appendChild(b);
  }
}

function syncLogo() {
  const has = !!app.draft.logo;
  el.fLogoImg.hidden = !has;
  el.fLogoClear.hidden = !has;
  if (has) el.fLogoImg.src = app.draft.logo;
}

/** 고른 그림을 256×256 정사각형으로 줄여 활동 안에 넣는다 */
async function readLogo(file) {
  const url = URL.createObjectURL(file);
  try {
    const img = await loadImage(url);
    const size = 256;
    const c = document.createElement('canvas');
    c.width = size; c.height = size;
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#FFFFFF';
    ctx.fillRect(0, 0, size, size);
    const scale = Math.max(size / img.width, size / img.height);
    ctx.drawImage(img, (size - img.width * scale) / 2, (size - img.height * scale) / 2, img.width * scale, img.height * scale);
    return c.toDataURL('image/png');
  } finally {
    URL.revokeObjectURL(url);
  }
}

function readForm() {
  const d = app.draft;
  d.name = el.fName.value.trim();
  d.date = el.fDate.value || today();
  d.title = el.fTitle.value.trim();
  d.sub = el.fSub.value.trim();
  d.missions = [...el.fMissions.querySelectorAll('input')].map((i) => i.value.trim());
}

let formRenderId = 0;
async function renderFormThemes() {
  const id = ++formRenderId;
  readForm();
  const logo = app.draft.logo ? await loadImage(app.draft.logo).catch(() => null) : null;
  await waitForFonts();
  if (id !== formRenderId) return;

  el.fThemes.innerHTML = '';
  for (const theme of themesFor(app.draft)) {
    const on = app.draft.themes.includes(theme.id);
    const card = document.createElement('button');
    card.type = 'button';
    card.className = 't-theme';
    card.setAttribute('role', 'checkbox');
    card.setAttribute('aria-checked', String(on));
    card.appendChild(renderStrip({ theme, filterId: 'original', sources: SAMPLES, logo, width: 200 }));
    const name = document.createElement('span');
    name.textContent = theme.name;
    card.appendChild(name);
    card.addEventListener('click', () => {
      const list = app.draft.themes;
      if (list.includes(theme.id)) {
        if (list.length === 1) { toast('테마는 하나 이상 골라 주세요.'); return; }
        list.splice(list.indexOf(theme.id), 1);
      } else {
        list.push(theme.id);
        list.sort((a, b) => ALL_THEME_IDS.indexOf(a) - ALL_THEME_IDS.indexOf(b));
      }
      card.setAttribute('aria-checked', String(list.includes(theme.id)));
    });
    el.fThemes.appendChild(card);
  }
}

async function saveForm() {
  readForm();
  const d = app.draft;
  if (!d.name) { toast('활동 이름을 써 주세요.'); el.fName.focus(); return; }
  const { isNew, ...data } = d;
  el.btnFormSave.disabled = true;
  try {
    await api.save(data);
    toast(isNew ? '활동을 만들었어요.' : '저장했어요.');
    await goHome();
  } catch (err) {
    toast(err.message);
  } finally {
    el.btnFormSave.disabled = false;
  }
}

/** 활동 설정만 지운다. 찍은 사진 폴더는 남는다 */
async function deleteActivity() {
  const d = app.draft;
  if (!confirm(`'${d.name}' 활동을 지울까요?\n찍은 사진은 지워지지 않고 사진 폴더에 그대로 남아요.`)) return;
  try {
    await api.remove(d.id);
    toast('활동을 지웠어요. 사진 폴더는 그대로 있어요.');
    await goHome();
  } catch (err) {
    toast(err.message);
  }
}

/* ── T3. 앨범 ──────────────────────────────── */

function freeAlbumUrls() {
  app.albumUrls.forEach((u) => URL.revokeObjectURL(u));
  app.albumUrls = [];
}

async function openAlbum(activity) {
  app.albumActivity = activity;
  el.albumTitle.textContent = activity.name;
  el.albumEyebrow.textContent = `앨범 · ${dotDate(activity.date)}`;
  el.albumGrid.innerHTML = '';
  el.albumEmpty.hidden = true;
  el.albumLead.textContent = '불러오는 중…';
  show('album');
  freeAlbumUrls();

  let list = [];
  try {
    list = await api.photos(activity.id);
  } catch (err) {
    toast(err.message);
  }
  el.albumEmpty.hidden = list.length > 0;
  el.albumLead.textContent = list.length
    ? `사진 ${list.length}장 · 누르면 크게 볼 수 있어요. 학생에게 줄지는 선생님이 정하시면 돼요. 사진 파일은 '폴더 열기'에 있어요.`
    : '';

  for (const photo of list) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 't-photo';
    const img = document.createElement('img');
    img.alt = photo.name;
    const cap = document.createElement('span');
    cap.textContent = photo.time;
    btn.append(img, cap);
    btn.addEventListener('click', () => openViewer(photo, img.src));
    el.albumGrid.appendChild(btn);
  }
  // 한 장씩 차례로 받아 온다 (한꺼번에 받으면 느린 PC에서 버벅인다)
  const imgs = [...el.albumGrid.querySelectorAll('img')];
  for (let i = 0; i < list.length; i++) {
    if (app.albumActivity !== activity) return;
    try {
      const url = await api.photoUrl(activity.id, list[i].name);
      app.albumUrls.push(url);
      imgs[i].src = url;
    } catch { /* 한 장 못 받아도 나머지는 보여 준다 */ }
  }
}

function openViewer(photo, src) {
  if (!src) return;
  app.viewing = photo;
  el.viewerImg.src = src;
  el.viewerName.textContent = photo.time;
  el.viewer.hidden = false;
}

function closeViewer() {
  el.viewer.hidden = true;
  app.viewing = null;
}

async function deleteViewing() {
  const photo = app.viewing;
  if (!photo || !confirm('이 사진을 지울까요?\n휴지통으로 가니까 나중에 되살릴 수 있어요.')) return;
  try {
    await api.deletePhoto(app.albumActivity.id, photo.name);
    closeViewer();
    toast('휴지통으로 보냈어요.');
    openAlbum(app.albumActivity);
  } catch (err) {
    toast(err.message);
  }
}

/* ════════════════════════════════════════════
   촬영 화면 (학생)
   ════════════════════════════════════════════ */

function applyThemeToUI(theme) {
  const root = document.documentElement.style;
  root.setProperty('--bg', theme.ui.bg);
  root.setProperty('--bg-soft', theme.ui.bgSoft);
  root.setProperty('--surface', theme.ui.surface);
  root.setProperty('--text', theme.ui.text);
  root.setProperty('--sub', theme.ui.sub);
  root.setProperty('--accent', theme.ui.accent);
  root.setProperty('--accent-text', theme.ui.accentText);
  root.setProperty('--line', theme.ui.line);
  root.setProperty('--panel', theme.ui.panel);
}

const currentTheme = () => getTheme(state.themes, state.themeId);
const hasMissions = () => state.missions.length > 0;

async function startBooth(activity) {
  stopCamPreview();   // 카메라 확인을 켜 둔 채로 촬영을 시작하면 카메라가 두 번 열린다
  state.activity = activity;
  state.missions = missionsOf(activity);
  state.shotCount = hasMissions() ? state.missions.length * MISSION_SHOTS : CONFIG.SHOT_COUNT;
  state.logoImage = activity.logo ? await loadImage(activity.logo).catch(() => null) : null;
  const allowed = activity.themes?.length ? activity.themes : ALL_THEME_IDS;
  state.themes = themesFor(activity).filter((t) => allowed.includes(t.id));
  if (!state.themes.length) state.themes = themesFor(activity);

  el.brandLogo.hidden = !activity.logo;
  if (activity.logo) el.brandLogo.src = activity.logo;
  el.brandEyebrow.textContent = [activity.sub, dotDate(activity.date)].filter(Boolean).join(' · ');
  el.brandTitle.textContent = activity.name;
  el.startLead.innerHTML = state.themes.length > 1 ? '마음에 드는 <b>프레임</b>을 골라 주세요' : '이 <b>프레임</b>으로 찍어요';
  el.noticeMission.hidden = !hasMissions();

  await waitForFonts();
  buildThemeCards();
  selectTheme(state.themes[0].id);
  reset();
  requestFullscreen();
  keepAwake();
}

function buildThemeCards() {
  el.themeList.innerHTML = '';
  // 교실 PC는 가로 화면이라 카드 수만큼만 칸을 만들어 가운데에 모은다
  el.themeList.style.gridTemplateColumns = `repeat(${state.themes.length}, minmax(0, ${state.themes.length === 1 ? 320 : 260}px))`;
  for (const theme of state.themes) {
    const card = document.createElement('button');
    card.type = 'button';
    card.className = 'theme-card';
    card.setAttribute('role', 'radio');
    card.setAttribute('aria-checked', 'false');
    card.dataset.theme = theme.id;

    const box = document.createElement('div');
    box.className = 'theme-card__preview';
    box.appendChild(renderStrip({ theme, filterId: 'original', sources: SAMPLES, logo: state.logoImage, width: 260 }));

    const name = document.createElement('p');
    name.className = 'theme-card__name';
    name.textContent = theme.name;

    const tag = document.createElement('p');
    tag.className = 'theme-card__tag';
    tag.textContent = theme.tagline;

    card.append(box, name, tag);
    card.addEventListener('click', () => selectTheme(theme.id));
    el.themeList.appendChild(card);
  }
}

function selectTheme(id) {
  state.themeId = id;
  applyThemeToUI(currentTheme());
  el.themeList.querySelectorAll('.theme-card').forEach((c) => {
    c.setAttribute('aria-checked', String(c.dataset.theme === id));
  });
  el.btnStart.disabled = false;
}

/* ── 촬영 ──────────────────────────────────── */

function resetShotDots() {
  el.shotDots.innerHTML = '';
  for (let i = 0; i < state.shotCount; i++) el.shotDots.appendChild(document.createElement('span'));
}

function showMission(shotIndex) {
  el.mission.hidden = !hasMissions();
  if (!hasMissions()) return;
  const m = Math.floor(shotIndex / MISSION_SHOTS);
  const take = (shotIndex % MISSION_SHOTS) + 1;
  el.missionNo.textContent = `미션 ${m + 1} · ${take}/${MISSION_SHOTS}`;
  el.missionText.textContent = state.missions[m];
}

async function startCapture() {
  show('capture');
  state.shots = [];
  state.picked = [];
  resetShotDots();
  showMission(0);
  el.cameraError.hidden = true;
  el.count.textContent = '';
  el.shotCounter.textContent = `1 / ${state.shotCount}`;
  el.captureHint.textContent = '카메라를 준비하고 있어요…';

  try {
    await camera.start();
  } catch (err) {
    el.cameraErrorText.textContent = describeCameraError(err);
    el.cameraError.hidden = false;
    el.captureHint.textContent = '';
    return;
  }

  el.captureHint.textContent = hasMissions() ? '위의 미션을 보고 포즈를 취해 주세요' : '화면을 보고 자연스럽게 포즈를 취해 주세요';
  await sleep(hasMissions() ? 1500 : 600);
  await runShotSequence();
}

async function runShotSequence() {
  for (let i = 0; i < state.shotCount; i++) {
    if (!document.getElementById('screen-capture').classList.contains('is-active')) return;
    el.shotCounter.textContent = `${i + 1} / ${state.shotCount}`;
    const missionChanged = hasMissions() && i % MISSION_SHOTS === 0 && i > 0;
    showMission(i);
    if (missionChanged) {
      // 새 미션이면 읽을 시간을 조금 더 준다
      el.mission.classList.remove('is-new');
      void el.mission.offsetWidth;
      el.mission.classList.add('is-new');
      await sleep(1200);
    }

    for (let n = CONFIG.COUNTDOWN_SEC; n >= 1; n--) {
      el.count.dataset.mode = 'number';
      el.count.textContent = String(n);
      el.count.classList.remove('is-pop');
      void el.count.offsetWidth;
      el.count.classList.add('is-pop');
      await sleep(1000);
    }

    el.count.dataset.mode = 'smile';
    el.count.textContent = '찰칵!';
    el.flash.classList.remove('is-on');
    void el.flash.offsetWidth;
    el.flash.classList.add('is-on');

    try {
      state.shots.push(camera.capture());
    } catch (err) {
      toast(describeCameraError(err));
      return;
    }

    el.shotDots.children[i]?.classList.add('is-done');
    await sleep(700);
    el.count.textContent = '';
  }

  camera.stop();
  await sleep(200);
  startSelect();
}

/* ── 사진 고르기 ────────────────────────────── */

const pickedCount = () => state.picked.filter((x) => x !== undefined).length;

function startSelect() {
  show('select');
  state.picked = hasMissions() ? Array(CONFIG.PICK_COUNT).fill(undefined) : [];
  el.selectLead.innerHTML = hasMissions()
    ? '미션마다 <b>마음에 드는 1장</b>을 골라 주세요'
    : '사진을 고르면 왼쪽에 <b>완성본</b>이 만들어져요';
  el.selectNote.textContent = hasMissions()
    ? `${CONFIG.SELECT_TIMEOUT_SEC}초 안에 고르지 않으면 자동으로 채워집니다.`
    : `${CONFIG.SELECT_TIMEOUT_SEC}초 안에 고르지 않으면 자동으로 채워집니다. 완성본의 사진을 끌면 순서가 바뀌어요.`;
  renderShotGrid();
  syncSelectionUI();
  startSelectTimer();
}

function renderShotGrid() {
  el.shotGrid.innerHTML = '';
  el.shotGrid.classList.toggle('grid--missions', hasMissions());

  let group = el.shotGrid;
  state.shots.forEach((shot, index) => {
    if (hasMissions() && index % MISSION_SHOTS === 0) {
      // 미션 하나 = 세로 한 줄 (미션 이름 + 그 미션 사진들)
      group = document.createElement('div');
      group.className = 'mgroup';
      const label = document.createElement('p');
      label.className = 'grid__label';
      label.textContent = `${index / MISSION_SHOTS + 1}. ${state.missions[index / MISSION_SHOTS]}`;
      group.appendChild(label);
      el.shotGrid.appendChild(group);
    }

    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'shot';
    btn.dataset.index = String(index);
    btn.setAttribute('aria-pressed', 'false');

    const img = document.createElement('img');
    img.src = shot.thumb;
    img.alt = `${index + 1}번째 사진`;

    const badge = document.createElement('span');
    badge.className = 'shot__badge';

    btn.append(img, badge);
    btn.addEventListener('click', () => togglePick(index));
    group.appendChild(btn);
  });
}

function togglePick(index) {
  if (hasMissions()) {
    // 미션 모드: 그 미션 자리에 이 사진을 넣는다 (다시 누르면 뺀다)
    const slot = Math.floor(index / MISSION_SHOTS);
    state.picked[slot] = state.picked[slot] === index ? undefined : index;
    syncSelectionUI();
    return;
  }
  const at = state.picked.indexOf(index);
  if (at >= 0) {
    state.picked.splice(at, 1);
  } else {
    if (state.picked.length >= CONFIG.PICK_COUNT) {
      toast(`${CONFIG.PICK_COUNT}장까지만 고를 수 있어요. 바꾸려면 선택된 사진을 한 번 더 눌러 주세요.`);
      return;
    }
    state.picked.push(index);
  }
  syncSelectionUI();
}

function syncSelectionUI() {
  el.shotGrid.querySelectorAll('.shot').forEach((btn) => {
    const index = Number(btn.dataset.index);
    const order = state.picked.indexOf(index);
    btn.setAttribute('aria-pressed', String(order >= 0));
    btn.querySelector('.shot__badge').textContent = order >= 0 ? String(order + 1) : '';
  });

  el.slotsCount.textContent = `${pickedCount()} / ${CONFIG.PICK_COUNT}`;
  el.btnToEdit.disabled = pickedCount() !== CONFIG.PICK_COUNT;
  renderStripPreview();
}

function renderStripPreview() {
  const theme = currentTheme();
  const sources = [];
  for (let i = 0; i < CONFIG.PICK_COUNT; i++) {
    const shotIndex = state.picked[i];
    sources[i] = shotIndex === undefined ? null : state.shots[shotIndex]?.canvas || null;
  }

  const canvas = renderStrip({
    theme,
    filterId: 'original',
    sources,
    logo: state.logoImage,
    width: CONFIG.STRIP_PREVIEW_WIDTH,
    placeholder: true,
  });

  el.stripCanvas.innerHTML = '';
  el.stripCanvas.appendChild(canvas);
  renderSlots(theme, canvas);
}

function renderSlots(theme, canvas) {
  el.slotRow.innerHTML = '';
  for (let position = 0; position < CONFIG.PICK_COUNT; position++) {
    const slot = document.createElement('div');
    slot.className = 'slot';
    slot.dataset.position = String(position);

    const shotIndex = state.picked[position];
    if (shotIndex === undefined) {
      slot.classList.add('is-empty');
    } else {
      slot.classList.add('is-filled');
      slot.dataset.thumb = state.shots[shotIndex].thumb;
      const order = document.createElement('span');
      order.className = 'slot__order';
      order.textContent = String(position + 1);
      slot.appendChild(order);
      if (!hasMissions()) attachDrag(slot, position);   // 미션 모드는 순서가 미션 순서로 정해져 있다
    }
    el.slotRow.appendChild(slot);
  }
  positionSlots(theme, canvas);
}

function positionSlots(theme = currentTheme(), canvas = el.stripCanvas.firstElementChild) {
  if (!canvas) return;
  const box = el.slotRow.getBoundingClientRect();
  const view = canvas.getBoundingClientRect();
  if (!view.width || !box.width) return;

  const g = getGeometry(theme, CONFIG.STRIP_PREVIEW_WIDTH);
  const scale = view.width / g.width;
  el.slotRow.querySelectorAll('.slot').forEach((slot) => {
    const cell = g.cells[Number(slot.dataset.position)];
    if (!cell) return;
    slot.style.left = `${view.left - box.left + cell.x * scale}px`;
    slot.style.top = `${view.top - box.top + cell.y * scale}px`;
    slot.style.width = `${cell.w * scale}px`;
    slot.style.height = `${cell.h * scale}px`;
  });
}

window.addEventListener('resize', () => {
  if ($('screen-select')?.classList.contains('is-active')) positionSlots();
});

function attachDrag(slot, position) {
  slot.addEventListener('pointerdown', (event) => {
    if (state.picked.length < 2) return;
    event.preventDefault();

    const startX = event.clientX;
    const startY = event.clientY;
    const rect = slot.getBoundingClientRect();

    const ghost = document.createElement('div');
    ghost.className = 'slot-ghost';
    if (slot.dataset.thumb) {
      const img = document.createElement('img');
      img.src = slot.dataset.thumb;
      ghost.appendChild(img);
    }
    Object.assign(ghost.style, { left: `${rect.left}px`, top: `${rect.top}px`, width: `${rect.width}px`, height: `${rect.height}px` });
    document.body.appendChild(ghost);
    slot.classList.add('is-dragging');
    slot.setPointerCapture?.(event.pointerId);

    let target = position;
    const onMove = (moveEvent) => {
      ghost.style.left = `${rect.left + moveEvent.clientX - startX}px`;
      ghost.style.top = `${rect.top + moveEvent.clientY - startY}px`;
      const under = document.elementFromPoint(moveEvent.clientX, moveEvent.clientY)?.closest('.slot');
      const next = under ? Number(under.dataset.position) : target;
      if (next !== target && next < state.picked.length) {
        target = next;
        el.slotRow.querySelectorAll('.slot').forEach((s) => {
          s.classList.toggle('is-over', Number(s.dataset.position) === target && target !== position);
        });
      }
    };
    const onUp = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onUp);
      window.removeEventListener('pointercancel', onUp);
      ghost.remove();
      slot.classList.remove('is-dragging');
      if (target !== position && target < state.picked.length) {
        const [moved] = state.picked.splice(position, 1);
        state.picked.splice(target, 0, moved);
      }
      syncSelectionUI();
    };
    window.addEventListener('pointermove', onMove, { passive: true });
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', onUp);
  });
}

function startSelectTimer() {
  let left = CONFIG.SELECT_TIMEOUT_SEC;
  el.selectTimer.textContent = String(left);
  el.selectTimer.classList.remove('is-urgent');
  const id = track(setInterval(() => {
    left -= 1;
    el.selectTimer.textContent = String(Math.max(0, left));
    el.selectTimer.classList.toggle('is-urgent', left <= 10);
    if (left <= 0) {
      clearInterval(id);
      timers.delete(id);
      autoFillPicks();
      goEdit();
    }
  }, 1000));
}

/** 시간이 다 되면 빈 자리를 무작위로 채운다 */
function autoFillPicks() {
  if (hasMissions()) {
    for (let slot = 0; slot < CONFIG.PICK_COUNT; slot++) {
      if (state.picked[slot] === undefined) state.picked[slot] = slot * MISSION_SHOTS + Math.floor(Math.random() * MISSION_SHOTS);
    }
    syncSelectionUI();
    return;
  }
  const remaining = state.shots.map((_, index) => index).filter((index) => !state.picked.includes(index));
  for (let i = remaining.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [remaining[i], remaining[j]] = [remaining[j], remaining[i]];
  }
  while (state.picked.length < CONFIG.PICK_COUNT && remaining.length) state.picked.push(remaining.pop());
  syncSelectionUI();
}

/* ── 보정 ──────────────────────────────────── */

const pickedSources = () => state.picked.map((index) => state.shots[index]?.canvas).filter(Boolean);

function goEdit() {
  clearTimers();
  if (pickedCount() < CONFIG.PICK_COUNT) autoFillPicks();
  show('edit');
  el.editThemeName.textContent = currentTheme().name;
  buildFilterButtons();
  renderPreview();
}

function buildFilterButtons() {
  el.filterList.innerHTML = '';
  FILTERS.forEach((filter) => {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'filter-btn';
    btn.setAttribute('role', 'radio');
    btn.setAttribute('aria-checked', String(filter.id === state.filterId));
    btn.dataset.filter = filter.id;
    btn.innerHTML = '<strong></strong><small></small>';
    btn.querySelector('strong').textContent = filter.name;
    btn.querySelector('small').textContent = filter.hint;
    btn.addEventListener('click', () => {
      state.filterId = filter.id;
      el.filterList.querySelectorAll('.filter-btn').forEach((b) => {
        b.setAttribute('aria-checked', String(b.dataset.filter === filter.id));
      });
      renderPreview();
    });
    el.filterList.appendChild(btn);
  });
}

function renderPreview() {
  const canvas = renderStrip({
    theme: currentTheme(),
    filterId: state.filterId,
    sources: pickedSources(),
    logo: state.logoImage,
    width: CONFIG.PREVIEW_WIDTH,
  });
  el.preview.innerHTML = '';
  el.preview.appendChild(canvas);
}

/* ── 완성 · 선생님께 보내기 ──────────────────── */

async function finish() {
  if (el.btnFinish.disabled) return;
  el.btnFinish.disabled = true;
  overlay('사진을 만들고 있어요…');
  try {
    await waitForFonts();
    const canvas = renderStrip({
      theme: currentTheme(),
      filterId: state.filterId,
      sources: pickedSources(),
      logo: state.logoImage,
      width: CONFIG.OUTPUT_WIDTH,
    });
    state.finalCanvas = canvas;

    overlay('선생님께 보내는 중…');
    const blob = await encodeJpeg(canvas);
    if (!blob) throw new Error('이미지를 저장하지 못했습니다.');
    await api.upload(state.activity.id, blob);

    overlay(null);
    showResult(canvas);
  } catch (err) {
    overlay(null);
    console.error(err);
    toast(`${err.message || '오류가 발생했습니다.'} 다시 눌러 주세요.`);
  } finally {
    el.btnFinish.disabled = false;
  }
}

function showResult(canvas) {
  show('result');
  el.resultThumb.innerHTML = '';
  el.resultThumb.appendChild(canvas);
  let left = 15;
  const update = () => {
    el.restartCount.textContent = `(${left})`;
    if (left <= 0) reset();
    left -= 1;
  };
  update();
  track(setInterval(update, 1000));
}

/** 촬영 화면 처음(테마 선택)으로 */
function reset() {
  clearTimers();
  camera.stop();
  StickerLayer.clear();
  state.shots = [];
  state.picked = [];
  state.filterId = DEFAULT_FILTER;
  state.finalCanvas = null;
  el.resultThumb.innerHTML = '';
  el.preview.innerHTML = '';
  el.shotGrid.innerHTML = '';
  el.slotRow.innerHTML = '';
  el.stripCanvas.innerHTML = '';
  show('start');
}

/* ── 키오스크 편의 ─────────────────────────── */

function requestFullscreen() {
  if (document.fullscreenElement) return;
  document.documentElement.requestFullscreen?.({ navigationUI: 'hide' }).catch(() => {});
}

let wakeLock = null;
async function keepAwake() {
  try { wakeLock = await navigator.wakeLock?.request('screen'); } catch { /* 지원 안 하면 무시 */ }
}
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'visible' && wakeLock?.released !== false && document.body.classList.contains('is-kiosk')) keepAwake();
});

document.addEventListener('contextmenu', (e) => {
  if (document.body.classList.contains('is-kiosk')) e.preventDefault();
});

/** '선생님' 버튼은 2초 동안 꾹 눌러야 선생님 화면으로 간다 (학생이 실수로 앨범을 보지 않게) */
function holdButton(btn, ms, done) {
  let id = null;
  const cancel = () => {
    clearTimeout(id);
    id = null;
    btn.classList.remove('is-holding');
  };
  btn.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    btn.classList.add('is-holding');
    btn.style.setProperty('--hold', `${ms}ms`);
    id = setTimeout(() => { cancel(); done(); }, ms);
  });
  ['pointerup', 'pointerleave', 'pointercancel'].forEach((t) => btn.addEventListener(t, cancel));
  btn.addEventListener('click', () => { if (!id) toast('선생님 화면으로 가려면 2초 동안 꾹 눌러 주세요.'); });
}

/* ── 이벤트 연결 ───────────────────────────── */

el.btnCam.addEventListener('click', () => (camPreview ? stopCamPreview() : startCamPreview()));
el.camSelect.addEventListener('change', () => {
  chooseCamera(el.camSelect.value);
  startCamPreview(el.camSelect.value);
});
el.btnNew.addEventListener('click', () => { stopCamPreview(); openForm(null); });
el.btnNewEmpty.addEventListener('click', () => openForm(null));

el.btnFormCancel.addEventListener('click', goHome);
el.btnFormSave.addEventListener('click', saveForm);
el.btnFormDelete.addEventListener('click', deleteActivity);
[el.fTitle, el.fSub, el.fDate, el.fName].forEach((input) => input.addEventListener('input', () => renderFormThemes()));
el.fLogo.addEventListener('change', async () => {
  const file = el.fLogo.files?.[0];
  el.fLogo.value = '';
  if (!file) return;
  try {
    app.draft.logo = await readLogo(file);
    syncLogo();
    renderFormThemes();
  } catch {
    toast('그림을 읽지 못했어요. PNG나 JPG 파일을 골라 주세요.');
  }
});
el.fLogoClear.addEventListener('click', () => {
  app.draft.logo = null;
  syncLogo();
  renderFormThemes();
});

el.btnAlbumBack.addEventListener('click', () => { freeAlbumUrls(); app.albumActivity = null; goHome(); });
el.btnAlbumFolder.addEventListener('click', () => api.openFolder(app.albumActivity.id).catch((err) => toast(err.message)));
el.btnAlbumShoot.addEventListener('click', () => { freeAlbumUrls(); startBooth(app.albumActivity); });
el.viewerClose.addEventListener('click', closeViewer);
el.viewerDelete.addEventListener('click', deleteViewing);
el.viewer.addEventListener('click', (e) => { if (e.target === el.viewer) closeViewer(); });
document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && !el.viewer.hidden) closeViewer(); });

holdButton(el.btnTeacher, 2000, goHome);
el.btnStart.addEventListener('click', () => {
  if (!state.themeId) return;
  requestFullscreen();
  show('notice');
});
el.btnNoticeBack.addEventListener('click', () => show('start'));
el.btnNoticeOk.addEventListener('click', startCapture);
el.btnCameraRetry.addEventListener('click', startCapture);
el.btnCameraHome.addEventListener('click', reset);
el.btnToEdit.addEventListener('click', goEdit);
el.btnBackSelect.addEventListener('click', () => {
  clearTimers();
  show('select');
  syncSelectionUI();
  startSelectTimer();
});
el.btnFinish.addEventListener('click', finish);
el.btnRestart.addEventListener('click', reset);

/* ── 부팅 ──────────────────────────────────── */

(async function boot() {
  if (!CONFIG.MIRROR) el.video.style.transform = 'none';
  if (!hasKey()) {
    document.body.innerHTML = '<p class="t-fatal">한결에서 <b>사진관</b> 타일을 눌러 열어 주세요.</p>';
    return;
  }
  try {
    app.info = await api.info();
  } catch (err) {
    toast(err.message);
  }
  await goHome();
})();
