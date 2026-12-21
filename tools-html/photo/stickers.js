/**
 * 스티커 레이어 — v1(거원제 2026)에서는 UI 를 노출하지 않는다.
 *
 * 합성 파이프라인에는 이미 자리를 잡아 두었기 때문에, 나중에 스티커를 추가할 때는
 *   1) StickerLayer.catalog 에 스티커를 등록하고
 *   2) mountUI() 를 구현해 편집 화면(#sticker-slot)에 붙이면 된다.
 * compositor / app 쪽은 수정할 필요가 없다.
 *
 * 스티커 좌표계는 스트립 전체 기준 0~1 정규화 좌표라서 미리보기와 최종 출력이
 * 자동으로 같은 결과를 낸다.
 */

/** @typedef {{ id:string, kind:'image'|'emoji', src?:HTMLImageElement, char?:string,
 *              x:number, y:number, scale:number, rotation:number }} StickerItem */

export const StickerLayer = {
  /** 사용 가능한 스티커 목록 (v1 은 비어 있음) */
  catalog: [],

  /** 현재 스트립에 올려진 스티커들 @type {StickerItem[]} */
  items: [],

  get enabled() {
    return this.catalog.length > 0;
  },

  add(item) {
    this.items.push({ x: 0.5, y: 0.5, scale: 0.18, rotation: 0, ...item });
    return this.items[this.items.length - 1];
  },

  remove(id) {
    this.items = this.items.filter((s) => s.id !== id);
  },

  clear() {
    this.items = [];
  },

  /**
   * 합성 시 호출된다. 아이템이 없으면 아무것도 하지 않는다.
   * @param {CanvasRenderingContext2D} ctx
   * @param {{width:number,height:number}} geom
   */
  render(ctx, geom, items = this.items) {
    if (!items || items.length === 0) return;

    for (const s of items) {
      const size = geom.width * s.scale;
      ctx.save();
      ctx.translate(s.x * geom.width, s.y * geom.height);
      ctx.rotate((s.rotation || 0) * Math.PI / 180);

      if (s.kind === 'emoji' && s.char) {
        ctx.font = `${size}px 'Apple Color Emoji','Segoe UI Emoji',sans-serif`;
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(s.char, 0, 0);
      } else if (s.src) {
        const ratio = s.src.naturalHeight / s.src.naturalWidth || 1;
        ctx.drawImage(s.src, -size / 2, -(size * ratio) / 2, size, size * ratio);
      }
      ctx.restore();
    }
  },

  /** 편집 화면에 스티커 UI 를 붙이는 자리. v1 미구현 — 확장 지점. */
  mountUI(/* container, onChange */) {
    return false;
  },
};
