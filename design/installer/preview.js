'use strict';

// Browser-only fixture. This file is outside the Electron packaging allowlist.
(() => {
  const samples = {
    update: 'Different mod version', fresh: 'First install', ready: 'Ready to play',
    repair: 'Damaged loader', missing: 'Game folder missing', blocked: 'Game still running',
    cleanup: 'Legacy library'
  };
  const steam = 'D:\\SteamLibrary\\steamapps\\common\\Cuphead';
  let scenario = 'update';
  let progressHandler;
  const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
  function inspect() {
    const fresh = scenario === 'fresh';
    return {
      valid: scenario !== 'missing', arch: 'x64', hasCore: !fresh,
      hasLoader: !fresh && scenario !== 'repair', hasPlugin: !fresh,
      matches: ['ready','repair','cleanup'].includes(scenario),
      ready: scenario === 'ready', legacy: scenario === 'cleanup' ? ['LiteNetLib.dll'] : []
    };
  }
  const sample = (dir = steam) => scenario === 'missing' ? null : { dir, state: inspect() };
  const demo = {
    preview: true,
    version: () => '1.7.0',
    detect: () => sample(),
    onProgress: callback => { progressHandler = callback; },
    verify: async () => { await delay(430); return inspect(); },
    open: () => feedback('Preview only · Explorer stayed closed.'),
    steam: () => feedback('Preview only · Steam stayed closed.'),
    launch: () => feedback('Preview only · This would launch Cuphead through Steam.'),
    browse: () => new Promise(resolve => {
      panel('Choose game folder', 'Sample libraries for this preview. Your files stay untouched.');
      const cancel = () => resolve(null);
      dialog.addEventListener('close', cancel, { once: true });
      for (const [path, value] of [[steam, 'update'], ['E:\\Games\\Cuphead', 'fresh'],
        ['C:\\Program Files (x86)\\Steam\\steamapps\\common\\Cuphead', 'ready']]) {
        option(path, () => {
          if (selection?.dir !== path) scenario = value;
          resolve(sample(path));
        }, false, selection?.dir === path);
      }
    }),
    install: async () => {
      if (scenario === 'blocked') {
        scenario = 'update';
        throw new Error('Close Cuphead completely, then try again.');
      }
      for (const [amount, text] of [[15, 'Checking BepInEx…'], [45, 'Updating CupheadOnline.dll…'],
        [85, 'Updating the remaining files…'], [92, 'Verifying your installation…']]) {
        await delay(630);
        progressHandler(amount, text);
      }
      await delay(580);
      scenario = 'ready';
      return inspect();
    }
  };
  $('preview').hidden = false;
  $('preview').onclick = () => {
    panel('Preview a setup state', 'All actions are simulated. Your files stay untouched.');
    for (const [key,label] of Object.entries(samples)) {
      option(label, () => {
        scenario = key;
        describe(sample());
        controls(false);
        if (key === 'blocked') run(install);
      }, false, key === scenario);
    }
  };
  document.title += ' · Preview';
  start(demo);
})();
