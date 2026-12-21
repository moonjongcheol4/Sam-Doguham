/**
 * 활동 목적 템플릿.
 * 선생님이 목적을 고르면 컷 4개의 미션과 프레임 큰 문구가 자동으로 채워진다 (고칠 수 있음).
 * 미션이 있으면 촬영 화면에 "1번 미션: …"이 뜨고, 미션마다 2장씩 찍어 1장씩 고른다.
 */
export const PURPOSES = [
  {
    id: 'intro',
    name: '자기소개',
    hint: '학기 초, 서로 알아 가기',
    title: '반가워, 나야!',
    missions: ['내 이름을 몸으로 표현하기', '내가 좋아하는 것 보여 주기', '올해 나의 목표 포즈', '옆 친구와 함께 한 컷'],
  },
  {
    id: 'team',
    name: '모둠 활동',
    hint: '모둠 결성·활동 기록',
    title: '우리 모둠 출동!',
    missions: ['모둠 구호 외치기', '각자 맡은 역할 포즈', '회의하는 모습', '해냈다! 하이파이브'],
  },
  {
    id: 'lesson',
    name: '수업 성찰',
    hint: '실험·탐구 과정을 네 컷으로',
    title: '오늘 배운 것',
    missions: ['궁금한 표정 (예상하기)', '열심히 탐구하는 모습', '결과를 확인한 순간', '깨달았다! 표정'],
  },
  {
    id: 'career',
    name: '진로 · 미래의 나',
    hint: '10년 뒤 나의 모습',
    title: '10년 뒤의 나',
    missions: ['내가 꿈꾸는 직업 포즈', '그 일을 하는 모습', '일하다 기쁜 순간', '미래의 나에게 한마디 포즈'],
  },
  {
    id: 'trip',
    name: '체험학습',
    hint: '현장에서 남기는 추억',
    title: '우리들의 체험학습',
    missions: ['출발! 신나는 표정', '가장 인상 깊은 것 가리키기', '친구와 함께', '오늘 하루 한 줄 포즈'],
  },
  {
    id: 'memory',
    name: '학급 추억',
    hint: '생일·행사·종업식',
    title: '우리 반 최고!',
    missions: [],
  },
  {
    id: 'free',
    name: '직접 정하기',
    hint: '미션 없이 자유롭게, 또는 직접 쓰기',
    title: '',
    missions: [],
  },
];

export function getPurpose(id) {
  return PURPOSES.find((p) => p.id === id) || PURPOSES[PURPOSES.length - 1];
}

/** 프레임 색으로 고를 수 있는 색 (하나만 고르면 테마 4종의 색이 모두 만들어진다) */
export const COLORS = [
  { name: '남색', hex: '#1E3A8A' },
  { name: '하늘', hex: '#28A0C7' },
  { name: '초록', hex: '#2E8B57' },
  { name: '보라', hex: '#6D4AB0' },
  { name: '분홍', hex: '#D6457A' },
  { name: '빨강', hex: '#C8362E' },
  { name: '주황', hex: '#E07A1F' },
  { name: '갈색', hex: '#8A5A3B' },
];
