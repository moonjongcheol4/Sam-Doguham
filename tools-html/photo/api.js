/**
 * 한결(이 컴퓨터 안의 사진관)과 주고받기.
 * 열쇠는 주소의 # 뒤(#k=…)에만 있어서 인터넷으로 나가지 않는다. 처음 읽은 뒤 주소에서 지운다.
 */
const KEY = (() => {
  const m = location.hash.match(/k=([A-Za-z0-9_-]+)/);
  if (m) {
    sessionStorage.setItem('hangyeol-key', m[1]);
    history.replaceState(null, '', location.pathname);
    return m[1];
  }
  return sessionStorage.getItem('hangyeol-key') || '';
})();

export const hasKey = () => KEY.length > 0;

async function call(method, path, body, type = 'application/json') {
  let res;
  try {
    res = await fetch(`/api/${path}`, {
      method,
      headers: { 'X-Hangyeol': KEY, ...(body ? { 'Content-Type': type } : {}) },
      body: body ? (type === 'application/json' ? JSON.stringify(body) : body) : undefined,
    });
  } catch {
    throw new Error('한결과 연결이 끊겼어요. 한결이 켜져 있는지 확인하고 인생네컷을 다시 열어 주세요.');
  }
  if (!res.ok) {
    const data = await res.json().catch(() => ({}));
    throw new Error(data.error || `한결이 요청을 받지 못했어요 (${res.status}).`);
  }
  return res;
}

export const api = {
  info: async () => (await call('GET', 'info')).json(),
  list: async () => (await call('GET', 'activities')).json(),
  save: (activity) => call('PUT', `activities/${activity.id}`, activity),
  remove: (id) => call('DELETE', `activities/${id}`),
  openFolder: (id) => call('POST', `activities/${id}/open`),
  photos: async (id) => (await call('GET', `activities/${id}/photos`)).json(),
  /** 사진 한 장을 화면에 보일 수 있는 주소(blob:)로 받아 온다 */
  photoUrl: async (id, name) => URL.createObjectURL(await (await call('GET', `activities/${id}/photos/${encodeURIComponent(name)}`)).blob()),
  upload: async (id, jpeg) => (await call('POST', `activities/${id}/photos`, jpeg, 'image/jpeg')).json(),
  deletePhoto: (id, name) => call('DELETE', `activities/${id}/photos/${encodeURIComponent(name)}`),
};
