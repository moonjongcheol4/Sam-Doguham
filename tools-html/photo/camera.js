/**
 * 카메라 제어 — getUserMedia 스트림을 열고, 한 컷씩 셀 비율(4:3)로 잘라 캡처한다.
 * 태블릿 4대가 각자 자기 브라우저에서 독립적으로 동작한다(서버 상태 없음).
 */
import { CONFIG } from './config.js';

export class Camera {
  constructor(videoEl) {
    this.video = videoEl;
    this.stream = null;
  }

  get ready() {
    return !!this.stream && this.video.readyState >= 2;
  }

  async start() {
    if (this.stream) return;

    this.stream = await openCamera(chosenCamera());

    this.video.srcObject = this.stream;
    this.video.setAttribute('playsinline', '');
    this.video.muted = true;
    await this.video.play();

    // 첫 프레임이 들어올 때까지 대기
    if (this.video.readyState < 2) {
      await new Promise((resolve) => {
        this.video.addEventListener('loadeddata', resolve, { once: true });
      });
    }
  }

  stop() {
    this.stream?.getTracks().forEach((track) => track.stop());
    this.stream = null;
    this.video.srcObject = null;
  }

  /**
   * 현재 프레임을 캔버스로 캡처한다.
   * @returns {{canvas: HTMLCanvasElement, thumb: string}}
   */
  capture() {
    const vw = this.video.videoWidth;
    const vh = this.video.videoHeight;
    if (!vw || !vh) throw new Error('카메라 프레임을 읽지 못했습니다.');

    // 출력 셀보다 조금 큰 해상도로 저장해 두면 리사이즈 품질이 좋다
    const targetW = Math.min(vw, 1440);
    const targetH = Math.round(targetW / CONFIG.CELL_ASPECT);

    const canvas = document.createElement('canvas');
    canvas.width = targetW;
    canvas.height = targetH;
    const ctx = canvas.getContext('2d');
    ctx.imageSmoothingQuality = 'high';

    if (CONFIG.MIRROR) {
      ctx.translate(targetW, 0);
      ctx.scale(-1, 1);
    }

    // 비디오를 4:3 으로 cover 크롭
    const scale = Math.max(targetW / vw, targetH / vh);
    const dw = vw * scale;
    const dh = vh * scale;
    ctx.drawImage(this.video, (targetW - dw) / 2, (targetH - dh) / 2, dw, dh);

    return { canvas, thumb: canvas.toDataURL('image/jpeg', 0.78) };
  }
}

/* ── 어떤 카메라를 쓸지 (한결 인생네컷) ──────────
   교실 PC에는 웹캠과 실물화상기가 함께 잡혀 있는 경우가 많다.
   선생님 화면의 '카메라 확인'에서 고른 카메라를 이 PC(이 브라우저)에 기억해 둔다. */
const CAMERA_KEY = 'hangyeol-photo-camera';

export function chosenCamera() {
  try { return localStorage.getItem(CAMERA_KEY) || ''; } catch { return ''; }
}

export function chooseCamera(deviceId) {
  try {
    if (deviceId) localStorage.setItem(CAMERA_KEY, deviceId);
    else localStorage.removeItem(CAMERA_KEY);
  } catch { /* 저장 못 해도 이번에는 그대로 쓴다 */ }
}

/** 고른 카메라를 연다. 그 카메라가 빠져 있으면 기본 카메라로 연다. */
export async function openCamera(deviceId = '') {
  if (!navigator.mediaDevices?.getUserMedia) {
    throw new Error('이 브라우저는 카메라를 지원하지 않습니다.');
  }
  const base = {
    width: { ideal: 1440 },
    height: { ideal: 1080 },
    aspectRatio: { ideal: CONFIG.CELL_ASPECT },
  };
  if (deviceId) {
    try {
      return await navigator.mediaDevices.getUserMedia({ audio: false, video: { ...base, deviceId: { exact: deviceId } } });
    } catch (err) {
      if (!['OverconstrainedError', 'NotFoundError', 'NotReadableError'].includes(err?.name)) throw err;
      // 고른 카메라를 못 찾으면(뽑혀 있거나 다른 PC) 기본 카메라로
    }
  }
  return navigator.mediaDevices.getUserMedia({ audio: false, video: { ...base, facingMode: 'user' } });
}

/** 이 PC의 카메라 목록. 권한을 받은 뒤에야 이름이 보인다. */
export async function listCameras() {
  const all = await navigator.mediaDevices.enumerateDevices();
  return all.filter((d) => d.kind === 'videoinput');
}

/** 카메라 오류를 학생/운영자가 알아볼 수 있는 문장으로 바꾼다. */
export function describeCameraError(err) {
  const name = err?.name || '';
  if (name === 'NotAllowedError' || name === 'SecurityError') {
    return '카메라 사용이 막혀 있어요. 창 위쪽의 카메라 표시(또는 … → 사이트 권한)에서 카메라를 허용한 뒤 다시 시도해 주세요.';
  }
  if (name === 'NotFoundError' || name === 'DevicesNotFoundError') {
    return '사용 가능한 카메라를 찾지 못했습니다.';
  }
  if (name === 'NotReadableError') {
    return '다른 프로그램(줌, 팀즈, 실물화상기 프로그램 등)이 카메라를 쓰고 있어요. 그 프로그램을 끈 뒤 다시 시도해 주세요.';
  }
  return err?.message || '카메라를 시작하지 못했습니다.';
}
