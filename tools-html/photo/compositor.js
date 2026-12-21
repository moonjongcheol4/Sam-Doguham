/**
 * 1 x 4 세로 스트립 합성기.
 *
 * 미리보기와 최종 출력이 같은 코드를 쓰기 때문에(가로 폭만 다름)
 * 화면에서 본 그대로가 저장된다.
 */
import { CONFIG } from './config.js';
import { applyFilter } from './filters.js';
import { StickerLayer } from './stickers.js';
import { roundRect } from './themes.js';

/** 테마별 여백 비율로 스트립 좌표를 계산한다. */
export function getGeometry(theme, width = CONFIG.OUTPUT_WIDTH) {
  const m = {
    padRatio: 0.042,
    gapRatio: 0.019,
    footerRatio: 0.275,
    radiusRatio: 0.012,
    ...(theme.metrics || {}),
  };

  const pad = Math.round(width * m.padRatio);
  const gap = Math.round(width * m.gapRatio);
  const cellW = width - pad * 2;
  const cellH = Math.round(cellW / CONFIG.CELL_ASPECT);
  const footerH = Math.round(width * m.footerRatio);
  const cellsBottom = pad + cellH * CONFIG.PICK_COUNT + gap * (CONFIG.PICK_COUNT - 1);
  const height = cellsBottom + footerH;

  const cells = [];
  for (let i = 0; i < CONFIG.PICK_COUNT; i++) {
    cells.push({ x: pad, y: pad + i * (cellH + gap), w: cellW, h: cellH });
  }

  return {
    width, height, pad, gap, cellW, cellH, footerH,
    radius: Math.round(width * m.radiusRatio),
    cells,
    footer: { x: pad, y: cellsBottom, w: cellW, h: footerH },
  };
}

/** 원본을 목표 비율에 맞춰 가운데를 잘라(cover) 오프스크린 캔버스로 만든다. */
function coverCanvas(source, w, h) {
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(w);
  canvas.height = Math.round(h);
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  ctx.imageSmoothingEnabled = true;
  ctx.imageSmoothingQuality = 'high';

  const sw = source.naturalWidth || source.videoWidth || source.width;
  const sh = source.naturalHeight || source.videoHeight || source.height;
  const scale = Math.max(canvas.width / sw, canvas.height / sh);
  const dw = sw * scale;
  const dh = sh * scale;

  ctx.drawImage(source, (canvas.width - dw) / 2, (canvas.height - dh) / 2, dw, dh);
  return canvas;
}

/**
 * 스트립을 그린다.
 * @param {{theme:object, filterId:string, sources:Array, logo:HTMLImageElement, width?:number}} opts
 * @returns {HTMLCanvasElement}
 */
export function renderStrip({ theme, filterId, sources, logo, width = CONFIG.OUTPUT_WIDTH, placeholder = false }) {
  const g = getGeometry(theme, width);

  const canvas = document.createElement('canvas');
  canvas.width = g.width;
  canvas.height = g.height;
  const ctx = canvas.getContext('2d');
  ctx.imageSmoothingEnabled = true;
  ctx.imageSmoothingQuality = 'high';

  theme.drawBackground(ctx, g, { logo });

  for (let i = 0; i < g.cells.length; i++) {
    const rect = g.cells[i];
    const source = sources[i];

    if (source) {
      const cell = coverCanvas(source, rect.w, rect.h);
      applyFilter(cell, filterId);

      ctx.save();
      roundRect(ctx, rect.x, rect.y, rect.w, rect.h, g.radius);
      ctx.clip();
      ctx.drawImage(cell, rect.x, rect.y, rect.w, rect.h);
      ctx.restore();
    } else if (placeholder) {
      // 선택 화면에서 아직 안 채워진 자리 — 몇 번째 칸인지 보여준다
      ctx.save();
      roundRect(ctx, rect.x, rect.y, rect.w, rect.h, g.radius);
      ctx.fillStyle = 'rgba(255,255,255,.62)';
      ctx.fill();
      ctx.setLineDash([g.width * 0.024, g.width * 0.016]);
      ctx.lineWidth = Math.max(2, g.width * 0.006);
      ctx.strokeStyle = 'rgba(80,92,125,.55)';
      ctx.stroke();
      ctx.setLineDash([]);
      ctx.fillStyle = 'rgba(80,92,125,.6)';
      ctx.font = `${g.width * 0.11}px 'Jua','Apple SD Gothic Neo',sans-serif`;
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(String(i + 1), rect.x + rect.w / 2, rect.y + rect.h / 2);
      ctx.restore();
    } else {
      ctx.save();
      ctx.fillStyle = 'rgba(0,0,0,.18)';
      roundRect(ctx, rect.x, rect.y, rect.w, rect.h, g.radius);
      ctx.fill();
      ctx.restore();
    }

    theme.drawCell?.(ctx, g, rect, i);
  }

  theme.drawFooter(ctx, g, { logo });

  // 스티커 레이어 — v1 에서는 비어 있다(확장 지점).
  StickerLayer.render(ctx, g);

  return canvas;
}

/** 목표 용량 이하가 될 때까지 JPEG 품질을 낮춰가며 인코딩한다. */
export async function encodeJpeg(canvas, maxBytes = CONFIG.MAX_UPLOAD_BYTES) {
  let last = null;
  for (const quality of [0.92, 0.86, 0.8, 0.72, 0.64, 0.55]) {
    const blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality));
    if (!blob) continue;
    last = blob;
    if (blob.size <= maxBytes) return blob;
  }
  return last;
}
