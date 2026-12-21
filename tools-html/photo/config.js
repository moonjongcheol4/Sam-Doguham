export const CONFIG = {
  /** 연속 촬영 장수 */
  SHOT_COUNT: 6,
  /** 학생이 고르는 장수 */
  PICK_COUNT: 4,
  /** 각 컷 촬영 전 카운트다운(초) */
  COUNTDOWN_SEC: 3,
  /** 사진 선택 제한 시간(초). 넘기면 무작위 자동 선택 */
  SELECT_TIMEOUT_SEC: 30,
  /** 결과 화면 자동 초기화(초) */
  RESULT_TIMEOUT_SEC: 180,
  /** 셀카처럼 좌우 반전해서 촬영/저장 */
  MIRROR: true,

  /** 최종 출력 스트립 가로 픽셀 (세로는 자동 계산: 1 x 4) */
  OUTPUT_WIDTH: 1080,
  /** 보정 화면 미리보기 가로 픽셀 */
  PREVIEW_WIDTH: 560,
  /** 사진 선택 화면의 실시간 스트립 미리보기 가로 픽셀 */
  STRIP_PREVIEW_WIDTH: 440,
  /** 한 컷의 가로:세로 비율 */
  CELL_ASPECT: 4 / 3,
  /** 업로드 목표 최대 용량 (Vercel Function 요청 한도 4.5MB 보다 여유있게) */
  MAX_UPLOAD_BYTES: 3.2 * 1024 * 1024,
};
