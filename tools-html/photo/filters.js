/**
 * 보정 프리셋.
 *  - css : 미리보기/썸네일용 (CSS filter)
 *  - apply : 최종 합성용 픽셀 연산
 *
 * canvas 의 ctx.filter 는 구형 iPadOS Safari 에서 동작하지 않으므로
 * 최종 합성은 항상 픽셀 단위로 직접 처리한다.
 */

export const FILTERS = [
  { id: 'original', name: '원본', hint: '있는 그대로', css: 'none' },
  { id: 'mono', name: '흑백', hint: '깔끔한 모노톤', css: 'grayscale(1) contrast(1.06)' },
  { id: 'sepia', name: '세피아', hint: '따뜻한 빈티지', css: 'sepia(.82) saturate(1.15) contrast(1.02)' },
  { id: 'film', name: '필름톤', hint: '쨍한 고대비', css: 'contrast(1.26) saturate(1.16) brightness(1.02)' },
];

export const DEFAULT_FILTER = 'original';

const clamp = (v) => (v < 0 ? 0 : v > 255 ? 255 : v);

function contrastLUT(amount, brightness = 1) {
  const lut = new Uint8ClampedArray(256);
  for (let i = 0; i < 256; i++) {
    const n = i / 255;
    lut[i] = clamp(((n - 0.5) * amount + 0.5) * 255 * brightness);
  }
  return lut;
}

/** 캔버스에 프리셋을 제자리(in-place)로 적용한다. */
export function applyFilter(canvas, id) {
  if (!id || id === 'original') return canvas;

  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  const image = ctx.getImageData(0, 0, canvas.width, canvas.height);
  const d = image.data;

  if (id === 'mono') {
    const lut = contrastLUT(1.06);
    for (let i = 0; i < d.length; i += 4) {
      const y = lut[(d[i] * 0.299 + d[i + 1] * 0.587 + d[i + 2] * 0.114) | 0];
      d[i] = d[i + 1] = d[i + 2] = y;
    }
  } else if (id === 'sepia') {
    const amount = 0.82;
    for (let i = 0; i < d.length; i += 4) {
      const r = d[i], g = d[i + 1], b = d[i + 2];
      const tr = 0.393 * r + 0.769 * g + 0.189 * b;
      const tg = 0.349 * r + 0.686 * g + 0.168 * b;
      const tb = 0.272 * r + 0.534 * g + 0.131 * b;
      d[i] = clamp(r + (tr - r) * amount);
      d[i + 1] = clamp(g + (tg - g) * amount);
      d[i + 2] = clamp(b + (tb - b) * amount);
    }
  } else if (id === 'film') {
    const lut = contrastLUT(1.26, 1.02);
    const sat = 1.16;
    for (let i = 0; i < d.length; i += 4) {
      const r = lut[d[i]], g = lut[d[i + 1]], b = lut[d[i + 2]];
      const lum = r * 0.299 + g * 0.587 + b * 0.114;
      d[i] = clamp(lum + (r - lum) * sat);
      d[i + 1] = clamp(lum + (g - lum) * sat);
      d[i + 2] = clamp(lum + (b - lum) * sat);
    }
  }

  ctx.putImageData(image, 0, 0);
  return canvas;
}

export function cssFor(id) {
  return FILTERS.find((f) => f.id === id)?.css || 'none';
}
