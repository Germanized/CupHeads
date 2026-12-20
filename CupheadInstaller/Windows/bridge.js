(() => {
  if (window !== window.top || location.href !== 'https://cupheads.invalid/index.html') return;
  const pending = new Map();
  let next = 0;
  let progress;
  function request(op, dir) {
    return new Promise((resolve, reject) => {
      const id = ++next;
      pending.set(id, { resolve, reject });
      chrome.webview.postMessage({ id, op, dir });
    });
  }
  chrome.webview.addEventListener('message', ({ data }) => {
    if (data.percent !== undefined) return progress?.(data.percent, data.message);
    const reply = pending.get(data.id);
    if (!reply) return;
    pending.delete(data.id);
    if (data.error) reply.reject(new Error(data.error));
    else reply.resolve(data.result);
  });
  window.installer = Object.freeze({
    version: () => request('version'),
    detect: () => request('detect'),
    browse: () => request('browse'),
    verify: dir => request('verify', dir),
    open: dir => request('open', dir),
    steam: () => request('steam'),
    launch: dir => request('launch', dir),
    install: dir => request('install', dir),
    onProgress: callback => { progress = callback; }
  });
})();
