/**
 * 테마 4종 — 활동마다 고른 색(팔레트)과 프레임 문구로 같은 4가지 스타일을 그린다.
 * (한결 인생네컷: event = { date, title, school } — 날짜 / 큰 문구 / 작은 문구)
 *
 * 하단 문구는 네 테마 모두 같은 구조로, 행사와 날짜가 한눈에 보이도록 크게 넣는다.
 *
 *        2026.11.17
 *          거원제
 *      [로고] 거원중학교
 *
 * buildThemes({ palette, event })  →  4개의 테마 객체 배열.
 * 각 테마는
 *   ui      : 화면(UI) 색상 토큰
 *   metrics : 스트립 여백 비율
 *   draw*   : 최종 이미지에 그려지는 프레임
 * 을 가진다. 새 학교를 추가해도 이 파일은 그대로 두면 된다 — schools.js 에만 등록하면 된다.
 * 스타일(구도) 자체를 하나 더 늘리고 싶으면 THEME_BUILDERS 배열에 함수 하나만 추가하면 된다.
 */
import { alpha, pastel } from './palette.js';

const DISPLAY = "'Jua','Apple SD Gothic Neo','Malgun Gothic',sans-serif";
const TEXT = "'Pretendard','Apple SD Gothic Neo','Malgun Gothic',sans-serif";
const WHITE = '#FFFFFF';

/* ── 그리기 헬퍼 ─────────────────────────────── */

export function roundRect(ctx, x, y, w, h, r) {
  const rr = Math.min(r, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + rr, y);
  ctx.arcTo(x + w, y, x + w, y + h, rr);
  ctx.arcTo(x + w, y + h, x, y + h, rr);
  ctx.arcTo(x, y + h, x, y, rr);
  ctx.arcTo(x, y, x + w, y, rr);
  ctx.closePath();
}

/** 사각형 안쪽으로 붙는 테두리 (사진을 덮지 않고 정확히 셀 안에 들어간다) */
function strokeInside(ctx, rect, radius, lineWidth, color) {
  const o = lineWidth / 2;
  ctx.strokeStyle = color;
  ctx.lineWidth = lineWidth;
  roundRect(ctx, rect.x + o, rect.y + o, rect.w - lineWidth, rect.h - lineWidth, Math.max(0, radius - o));
  ctx.stroke();
}

/** 로고를 원형 배지로 그린다 */
function logoBadge(ctx, logo, cx, cy, size, { ring = null, ringWidth = 0, plate = WHITE } = {}) {
  if (!logo) return;   // 로고를 안 넣은 활동은 배지를 그리지 않는다
  const r = size / 2;
  ctx.save();
  if (plate) {
    ctx.fillStyle = plate;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.fill();
  }
  if (logo) {
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.clip();
    ctx.drawImage(logo, cx - r, cy - r, size, size);
    ctx.restore();
  }
  if (ring && ringWidth > 0) {
    ctx.strokeStyle = ring;
    ctx.lineWidth = ringWidth;
    ctx.beginPath();
    ctx.arc(cx, cy, r + ringWidth / 2, 0, Math.PI * 2);
    ctx.stroke();
  }
  ctx.restore();
}

/** seed 고정 난수 — 장식이 매번 같은 자리에 오도록 */
function rng(seed) {
  let s = seed >>> 0;
  return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296);
}

function heart(ctx, cx, cy, size, color) {
  const s = size / 2;
  ctx.save();
  ctx.fillStyle = color;
  ctx.translate(cx, cy);
  ctx.beginPath();
  ctx.moveTo(0, s * 0.75);
  ctx.bezierCurveTo(-s * 1.5, -s * 0.35, -s * 0.55, -s * 1.25, 0, -s * 0.42);
  ctx.bezierCurveTo(s * 0.55, -s * 1.25, s * 1.5, -s * 0.35, 0, s * 0.75);
  ctx.fill();
  ctx.restore();
}

function triangle(ctx, cx, cy, size, color) {
  const s = size / 2;
  ctx.save();
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.moveTo(cx, cy - s);
  ctx.lineTo(cx + s, cy + s);
  ctx.lineTo(cx - s, cy + s);
  ctx.closePath();
  ctx.fill();
  ctx.restore();
}

/**
 * 공통 하단 문구.
 *   2026.11.17  /  행사명  /  [로고] 학교명
 */
function eventFooter(ctx, g, logo, event, opts) {
  const f = g.footer;
  const W = g.width;
  const cx = W / 2;

  ctx.textAlign = 'center';
  ctx.textBaseline = 'alphabetic';

  // 날짜
  ctx.fillStyle = opts.dateColor;
  ctx.font = `800 ${W * 0.031}px ${TEXT}`;
  ctx.letterSpacing = `${W * 0.004}px`;
  ctx.fillText(event.date, cx, f.y + f.h * 0.215);
  ctx.letterSpacing = '0px';

  // 행사명 (가장 크게)
  ctx.fillStyle = opts.titleColor;
  ctx.font = `${W * 0.088}px ${DISPLAY}`;
  ctx.fillText(event.title, cx, f.y + f.h * 0.575);

  // 로고 + 학교명
  const badge = logo ? W * 0.056 : 0;
  const gap = logo ? W * 0.018 : 0;
  ctx.font = `700 ${W * 0.031}px ${TEXT}`;
  const textW = ctx.measureText(event.school).width;
  const totalW = badge + gap + textW;
  const rowY = f.y + f.h * 0.845;

  logoBadge(ctx, logo, cx - totalW / 2 + badge / 2, rowY - badge * 0.34, badge, {
    ring: opts.badgeRing, ringWidth: opts.badgeRing ? W * 0.003 : 0, plate: WHITE,
  });

  ctx.textAlign = 'left';
  ctx.fillStyle = opts.schoolColor;
  ctx.fillText(event.school, cx - totalW / 2 + badge + gap, rowY);
  ctx.textAlign = 'center';
}

/* ── 테마 스타일 4종 (팔레트 P + 행사정보 event 를 받아 테마 객체를 만든다) ── */

function heritageTheme(P, event, shortName) {
  return {
    id: 'heritage',
    name: '클래식 액자',
    tagline: '진한 바탕 · 포인트색 이중 액자',
    swatch: [P.navyDeep, P.gold, WHITE],
    ui: {
      bg: P.navyDeep, bgSoft: P.navySoft, surface: 'rgba(255,255,255,.08)',
      text: '#FFFFFF', sub: alpha(WHITE, .68), accent: P.gold, accentText: P.navyDeep,
      line: alpha(P.gold, .4), panel: 'rgba(0,0,0,.24)',
    },
    metrics: { padRatio: 0.075, gapRatio: 0.024, footerRatio: 0.3, radiusRatio: 0.004 },

    drawBackground(ctx, g) {
      const grd = ctx.createLinearGradient(0, 0, 0, g.height);
      grd.addColorStop(0, P.navySoft);
      grd.addColorStop(1, P.navyDeep);
      ctx.fillStyle = grd;
      ctx.fillRect(0, 0, g.width, g.height);

      // 이중 금테
      const o1 = g.pad * 0.3;
      const o2 = g.pad * 0.52;
      ctx.strokeStyle = P.gold;
      ctx.lineWidth = Math.max(3, g.width * 0.005);
      ctx.strokeRect(o1, o1, g.width - o1 * 2, g.height - o1 * 2);
      ctx.strokeStyle = alpha(P.gold, .55);
      ctx.lineWidth = Math.max(1.5, g.width * 0.002);
      ctx.strokeRect(o2, o2, g.width - o2 * 2, g.height - o2 * 2);

      // 모서리 장식
      const len = g.width * 0.055;
      ctx.strokeStyle = P.goldSoft;
      ctx.lineWidth = Math.max(3, g.width * 0.005);
      for (const [x, y, sx, sy] of [
        [o1, o1, 1, 1],
        [g.width - o1, o1, -1, 1],
        [o1, g.height - o1, 1, -1],
        [g.width - o1, g.height - o1, -1, -1],
      ]) {
        ctx.beginPath();
        ctx.moveTo(x + sx * len, y);
        ctx.lineTo(x + sx * len * 0.35, y);
        ctx.lineTo(x + sx * len * 0.35, y + sy * len * 0.65);
        ctx.stroke();
      }
    },

    drawCell(ctx, g, rect) {
      strokeInside(ctx, rect, g.radius, Math.max(3, g.width * 0.0045), P.gold);
    },

    drawFooter(ctx, g, { logo }) {
      const f = g.footer;
      ctx.strokeStyle = alpha(P.gold, .5);
      ctx.lineWidth = Math.max(1.5, g.width * 0.002);
      ctx.beginPath();
      ctx.moveTo(f.x + f.w * 0.18, f.y + g.gap * 0.7);
      ctx.lineTo(f.x + f.w * 0.82, f.y + g.gap * 0.7);
      ctx.stroke();

      eventFooter(ctx, g, logo, event, {
        dateColor: P.goldSoft,
        titleColor: WHITE,
        schoolColor: alpha(WHITE, .8),
        badgeRing: alpha(P.gold, .9),
      });
    },
  };
}

function youthTheme(P, event, shortName) {
  return {
    id: 'youth',
    name: '파스텔',
    tagline: '파스텔 · 밝고 화사하게',
    swatch: [pastel(P.gold, .55), pastel(P.red, .62), pastel(P.navy, .68)],
    ui: {
      bg: pastel(P.gold, .93), bgSoft: pastel(P.red, .9), surface: alpha(P.navy, .06),
      text: P.navyDeep, sub: alpha(P.navyDeep, .68), accent: P.navy, accentText: '#FFFFFF',
      line: alpha(P.navy, .2), panel: alpha(P.navy, .05),
    },
    metrics: { padRatio: 0.092, gapRatio: 0.03, footerRatio: 0.3, radiusRatio: 0.012 },

    drawBackground(ctx, g) {
      const grd = ctx.createLinearGradient(0, 0, g.width * 0.35, g.height);
      grd.addColorStop(0, pastel(P.gold, .55));
      grd.addColorStop(0.3, pastel(P.red, .62));
      grd.addColorStop(0.62, pastel(P.navy, .68));
      grd.addColorStop(1, pastel(P.teal, .6));
      ctx.fillStyle = grd;
      ctx.fillRect(0, 0, g.width, g.height);

      // 큼직한 색 블롭 — 여백이 화사해 보이도록
      const blobs = [
        [0.08, 0.06, 0.16, alpha(WHITE, .55)],
        [0.95, 0.19, 0.13, alpha(P.goldSoft, .55)],
        [0.04, 0.42, 0.12, alpha(P.red, .35)],
        [0.97, 0.58, 0.15, alpha(P.primaryBright, .35)],
        [0.06, 0.78, 0.14, alpha(P.teal, .4)],
        [0.93, 0.9, 0.12, alpha(WHITE, .6)],
      ];
      for (const [bx, by, br, color] of blobs) {
        ctx.fillStyle = color;
        ctx.beginPath();
        ctx.arc(g.width * bx, g.height * by, g.width * br, 0, Math.PI * 2);
        ctx.fill();
      }

      // 상단·하단 물결
      ctx.save();
      ctx.strokeStyle = alpha(WHITE, .85);
      ctx.lineWidth = Math.max(3, g.width * 0.006);
      ctx.lineCap = 'round';
      for (const [baseY, amp] of [[g.pad * 0.42, g.width * 0.014], [g.height - g.pad * 0.42, g.width * 0.014]]) {
        for (let k = 0; k < 2; k++) {
          ctx.beginPath();
          const y0 = baseY + k * g.width * 0.026 * (baseY < g.height / 2 ? 1 : -1);
          for (let x = g.width * 0.06; x <= g.width * 0.94; x += 4) {
            const y = y0 + Math.sin((x / g.width) * Math.PI * 6) * amp;
            x === g.width * 0.06 ? ctx.moveTo(x, y) : ctx.lineTo(x, y);
          }
          ctx.stroke();
        }
      }
      ctx.restore();
    },

    drawCell(ctx, g, rect) {
      ctx.save();
      ctx.shadowColor = 'rgba(70,60,90,.18)';
      ctx.shadowBlur = g.width * 0.016;
      ctx.shadowOffsetY = g.width * 0.004;
      strokeInside(ctx, rect, g.radius, Math.max(7, g.width * 0.011), WHITE);
      ctx.restore();
    },

    drawFooter(ctx, g, { logo }) {
      eventFooter(ctx, g, logo, event, {
        dateColor: P.red,
        titleColor: P.navy,
        schoolColor: alpha(P.navy, .72),
        badgeRing: alpha(WHITE, .95),
      });
    },
  };
}

function symbolTheme(P, event, shortName) {
  return {
    id: 'symbol',
    name: '팝 도형',
    tagline: '화이트 · 하트·세모·동그라미',
    swatch: [WHITE, P.gold, P.red],
    ui: {
      bg: '#FFFFFF', bgSoft: pastel(P.navy, .92), surface: alpha(P.navy, .05),
      text: P.ink, sub: alpha(P.ink, .68), accent: P.red, accentText: '#FFFFFF',
      line: alpha(P.navy, .16), panel: alpha(P.navy, .045),
    },
    metrics: { padRatio: 0.092, gapRatio: 0.03, footerRatio: 0.29, radiusRatio: 0.014 },

    drawBackground(ctx, g) {
      ctx.fillStyle = '#FDFDFA';
      ctx.fillRect(0, 0, g.width, g.height);

      // 위·아래 파스텔 블록
      ctx.fillStyle = pastel(P.gold, .86);
      roundRect(ctx, -g.width * 0.1, -g.height * 0.06, g.width * 1.2, g.height * 0.15, g.width * 0.06);
      ctx.fill();
      ctx.fillStyle = pastel(P.teal, .86);
      roundRect(ctx, -g.width * 0.1, g.height - g.height * 0.055, g.width * 1.2, g.height * 0.12, g.width * 0.06);
      ctx.fill();

      // 여백에 로고 색 도형 뿌리기
      const rand = rng(20261117);
      const margin = g.pad;
      for (let i = 0; i < 30; i++) {
        const left = rand() < 0.5;
        const t = 0.18 + rand() * 0.64;          // 여백 안쪽에 고르게
        const x = left ? margin * t : g.width - margin * t;
        const y = g.pad * 0.9 + rand() * (g.height - g.pad * 2.2);
        const s = g.width * (0.032 + rand() * 0.026);
        const kind = rand();

        ctx.save();
        ctx.globalAlpha = 0.92;
        if (kind < 0.3) {
          ctx.fillStyle = P.gold;
          ctx.beginPath();
          ctx.arc(x, y, s / 2, 0, Math.PI * 2);
          ctx.fill();
        } else if (kind < 0.55) {
          heart(ctx, x, y, s, P.red);
        } else if (kind < 0.8) {
          triangle(ctx, x, y, s, P.teal);
        } else {
          ctx.fillStyle = P.navy;
          ctx.beginPath();
          ctx.arc(x, y, s * 0.3, 0, Math.PI * 2);
          ctx.fill();
        }
        ctx.restore();
      }
    },

    drawCell(ctx, g, rect) {
      ctx.save();
      ctx.shadowColor = alpha(P.ink, .16);
      ctx.shadowBlur = g.width * 0.014;
      ctx.shadowOffsetY = g.width * 0.004;
      strokeInside(ctx, rect, g.radius, Math.max(5, g.width * 0.008), WHITE);
      ctx.restore();
      strokeInside(ctx, rect, g.radius, Math.max(1, g.width * 0.0016), alpha(P.ink, .12));
    },

    drawFooter(ctx, g, { logo }) {
      eventFooter(ctx, g, logo, event, {
        dateColor: P.red,
        titleColor: P.navy,
        schoolColor: alpha(P.ink, .68),
        badgeRing: alpha(P.navy, .18),
      });
    },
  };
}

function spaceTheme(P, event, shortName) {
  return {
    id: 'space',
    name: '컬러 블록',
    tagline: '원색 블록 · 발랄하게',
    swatch: [P.red, P.primaryBright, P.gold],
    ui: {
      bg: pastel(P.gold, .95), bgSoft: pastel(P.gold, .85), surface: alpha(P.navy, .07),
      text: P.navy, sub: alpha(P.navy, .62), accent: P.red, accentText: '#FFFFFF',
      line: alpha(P.navy, .2), panel: alpha(P.navy, .05),
    },
    metrics: { padRatio: 0.098, gapRatio: 0.03, footerRatio: 0.31, radiusRatio: 0.006 },

    drawBackground(ctx, g, { logo } = {}) {
      ctx.fillStyle = WHITE;
      ctx.fillRect(0, 0, g.width, g.height);

      const bar = g.pad;

      // 좌우 여백을 색 블록으로 채운다 (몬드리안 느낌)
      const leftBlocks = [
        [0, 0.00, 0.20, P.red],
        [0, 0.20, 0.34, P.gold],
        [0, 0.54, 0.18, WHITE],
        [0, 0.72, 0.28, P.primaryBright],
      ];
      const rightBlocks = [
        [1, 0.00, 0.28, P.primaryBright],
        [1, 0.28, 0.16, WHITE],
        [1, 0.44, 0.30, P.tealAlt],
        [1, 0.74, 0.26, P.gold],
      ];
      for (const [side, from, size, color] of [...leftBlocks, ...rightBlocks]) {
        ctx.fillStyle = color;
        ctx.fillRect(side ? g.width - bar : 0, g.height * from, bar, g.height * size);
      }

      // 상단 띠
      ctx.fillStyle = P.red;
      ctx.fillRect(0, 0, g.width, g.pad * 0.55);
      ctx.fillStyle = P.gold;
      ctx.fillRect(0, g.pad * 0.55, g.width, g.pad * 0.2);

      // 모서리 로고 배지
      const bs = g.pad * 0.78;
      logoBadge(ctx, logo, g.width - g.pad * 0.5, g.pad * 1.55, bs, {
        ring: P.navy, ringWidth: g.width * 0.003, plate: WHITE,
      });
      logoBadge(ctx, logo, g.pad * 0.5, g.height - g.pad * 1.9, bs, {
        ring: P.navy, ringWidth: g.width * 0.003, plate: WHITE,
      });

      // 블록 구분선
      ctx.strokeStyle = alpha(P.navy, .35);
      ctx.lineWidth = Math.max(2, g.width * 0.003);
      ctx.strokeRect(bar / 2 - bar / 2, 0, bar, g.height);
      ctx.strokeRect(g.width - bar, 0, bar, g.height);
    },

    drawCell(ctx, g, rect) {
      ctx.save();
      ctx.shadowColor = alpha(P.navy, .2);
      ctx.shadowBlur = g.width * 0.014;
      strokeInside(ctx, rect, g.radius, Math.max(8, g.width * 0.012), WHITE);
      ctx.restore();
      strokeInside(ctx, rect, g.radius, Math.max(2, g.width * 0.003), P.navy);
    },

    drawFooter(ctx, g, { logo }) {
      const f = g.footer;

      // 흰 카드 위에 문구 — 원색 배경에서도 또렷하게
      ctx.save();
      ctx.shadowColor = alpha(P.navy, .22);
      ctx.shadowBlur = g.width * 0.02;
      ctx.fillStyle = WHITE;
      roundRect(ctx, f.x, f.y + g.gap * 0.3, f.w, f.h - g.gap * 1.1, g.width * 0.02);
      ctx.fill();
      ctx.restore();

      ctx.strokeStyle = P.navy;
      ctx.lineWidth = Math.max(2, g.width * 0.003);
      roundRect(ctx, f.x, f.y + g.gap * 0.3, f.w, f.h - g.gap * 1.1, g.width * 0.02);
      ctx.stroke();

      eventFooter(ctx, g, logo, event, {
        dateColor: P.red,
        titleColor: P.navy,
        schoolColor: alpha(P.navy, .72),
        badgeRing: alpha(P.navy, .2),
      });
    },
  };
}

const THEME_BUILDERS = [heritageTheme, youthTheme, symbolTheme, spaceTheme];

/**
 * 학교 하나(팔레트 + 행사정보)로 테마 4종을 만든다.
 * @param {{palette: object, event: object, shortName: string}} school
 */
export function buildThemes({ palette, event, shortName }) {
  return THEME_BUILDERS.map((build) => build(palette, event, shortName));
}

export function getTheme(themes, id) {
  return themes.find((t) => t.id === id) || themes[0];
}
