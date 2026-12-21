/**
 * 색상 유틸 + 학교 팔레트 자동 생성.
 *
 * 새 학교를 추가할 때 필요한 건 로고에서 뽑은 대표 색(seed) 하나뿐이다.
 * deriveSchoolPalette() 가 그 한 색으로 테마 4종이 함께 쓰는 전체 팔레트를 절차적으로 만든다.
 * (손으로 하나하나 고른 팔레트를 쓰고 싶으면 schools.js 에서 palette 를 직접 정의해도 된다 —
 *  거원중학교(GEOWON_PALETTE)가 그 예시다.)
 */

function hexToRgb(hex) {
  const m = hex.replace('#', '');
  const full = m.length === 3 ? m.split('').map((c) => c + c).join('') : m;
  const n = parseInt(full, 16);
  return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255 };
}

function rgbToHex(r, g, b) {
  const c = (v) => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0');
  return `#${c(r)}${c(g)}${c(b)}`.toUpperCase();
}

function rgbToHsl(r, g, b) {
  r /= 255; g /= 255; b /= 255;
  const max = Math.max(r, g, b), min = Math.min(r, g, b);
  const l = (max + min) / 2;
  if (max === min) return { h: 0, s: 0, l: l * 100 };

  const d = max - min;
  const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
  let h;
  switch (max) {
    case r: h = (g - b) / d + (g < b ? 6 : 0); break;
    case g: h = (b - r) / d + 2; break;
    default: h = (r - g) / d + 4;
  }
  return { h: h * 60, s: s * 100, l: l * 100 };
}

function hslToRgb(h, s, l) {
  h = ((h % 360) + 360) % 360;
  s /= 100; l /= 100;
  const c = (1 - Math.abs(2 * l - 1)) * s;
  const x = c * (1 - Math.abs(((h / 60) % 2) - 1));
  const m = l - c / 2;
  const [r, g, b] =
    h < 60 ? [c, x, 0] : h < 120 ? [x, c, 0] : h < 180 ? [0, c, x]
    : h < 240 ? [0, x, c] : h < 300 ? [x, 0, c] : [c, 0, x];
  return { r: (r + m) * 255, g: (g + m) * 255, b: (b + m) * 255 };
}

export function hexToHsl(hex) {
  const { r, g, b } = hexToRgb(hex);
  return rgbToHsl(r, g, b);
}

/** HSL 값으로 hex 색을 만든다. */
export function hsl(h, s, l) {
  const { r, g, b } = hslToRgb(h, s, l);
  return rgbToHex(r, g, b);
}

/** hex 색에 alpha 를 입혀 rgba() 문자열로 바꾼다. */
export function alpha(hex, a) {
  const { r, g, b } = hexToRgb(hex);
  return `rgba(${r},${g},${b},${a})`;
}

/** hex 색을 흰색 쪽으로 amount(0~1)만큼 옅게 섞는다 — 파스텔 버전을 즉석에서 만들 때 쓴다. */
export function pastel(hex, amount = 0.8) {
  const { r, g, b } = hexToRgb(hex);
  const mix = (c) => c + (255 - c) * amount;
  return rgbToHex(mix(r), mix(g), mix(b));
}

const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));

/**
 * 로고 대표색(seedHex) 하나로 팔레트 전체를 만든다.
 * 배색은 3색 배색(triadic)을 기본으로 한다 — seed 색상환에서 ±150~180° 떨어진
 * 색을 골라 보색/포인트 색으로 쓰고, 명도·채도만 역할별로 다르게 조정한다.
 */
export function deriveSchoolPalette(seedHex) {
  const { h, s } = hexToHsl(seedHex);
  const warm = h + 180;   // 보색 — 골드/오렌지 포인트
  const pop = h + 150;    // 레드 계열 포인트
  const cool = h - 40;    // 그린/틸 계열 포인트

  return {
    navy: hsl(h, clamp(s, 48, 78), 32),
    navyDeep: hsl(h, clamp(s + 6, 55, 85), 17),
    navySoft: hsl(h, clamp(s, 42, 75), 24),
    primaryBright: hsl(h, clamp(s + 14, 68, 94), 52),

    gold: hsl(warm, 78, 57),
    goldSoft: hsl(warm, 80, 74),

    red: hsl(pop, 62, 53),

    teal: hsl(cool, 46, 42),
    tealAlt: hsl(cool, 52, 38),

    ink: hsl(h, 34, 20),

    white: '#FFFFFF',
  };
}
