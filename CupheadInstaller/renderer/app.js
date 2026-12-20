'use strict';

const $ = id => document.getElementById(id);
let api = window.installer;
let selection;
let version;
let installing = false;
let busy = false;
let timer;
const dialog = document.querySelector('dialog');
const caps = document.querySelectorAll('.arcade');
const themes = { cupheads: 'CupHeads', indigo: 'Indigo', sunset: 'Sunset', arcade: 'Arcade' };

function theme(name) {
  try { localStorage.setItem('finish', name); } catch {}
  const arcade = name === 'arcade';
  document.body.dataset.skin = name;
  document.body.classList.toggle('glass', !arcade);
  // The arcade faceplate uses the space occupied by the toolbar in the glass themes.
  if (arcade) {
    $('percent').before($('notes'));
    $('preview').before($('appearance'));
  } else {
    document.querySelector('.controls').before($('notes'), $('appearance'));
  }
}

function finish(button) {
  try { localStorage.setItem('accent',button.dataset.tone); } catch {}
  document.body.dataset.finish = button.dataset.tone;
  for (const cap of caps) cap.setAttribute('aria-pressed', cap === button);
}

for (const cap of caps) {
  cap.onclick = () => finish(cap);
  const hint = document.createElement('div');
  hint.className = 'hint';
  hint.setAttribute('aria-hidden', 'true');
  hint.textContent = cap.dataset.tip;
  cap.append(hint);
}

document.addEventListener('keydown', event => {
  if (busy || dialog.open || event.repeat || event.altKey || event.ctrlKey || event.metaKey) return;
  if (event.key !== '1' && event.key !== '2') return;
  if (document.body.dataset.skin !== 'arcade') {
    theme(event.key === '1' ? 'cupheads' : 'indigo');
    return;
  }
  const cap = caps[Number(event.key) - 1];
  cap.classList.add('pushed');
  finish(cap);
});
function release() { for (const cap of caps) cap.classList.remove('pushed'); }
document.addEventListener('keyup', release);
window.addEventListener('blur', release);

function feedback(text) {
  clearTimeout(timer);
  $('toast').textContent = text;
  $('toast').hidden = false;
  timer = setTimeout(() => $('toast').hidden = true, 2400);
}

function lamp(id, label, light) {
  $(id).textContent = label;
  $(id).dataset.light = light;
}

function state(title, explanation, button, icon) {
  $('headline').textContent = title;
  $('detail').textContent = explanation;
  $('action').textContent = button;
  $('actionIcon').setAttribute('href', '#' + icon);
  if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
    $('headline').parentElement.animate([
      { opacity: .55, transform: 'translateY(4px)' },
      { opacity: 1, transform: 'none' }
    ], { duration: 167, easing: 'ease-out' });
  }
}

function panel(title, description) {
  $('title').textContent = title;
  $('content').replaceChildren();
  if (description) paragraph(description);
  dialog.showModal();
}

function paragraph(text, tag = 'p') {
  const node = document.createElement(tag);
  node.textContent = text;
  $('content').append(node);
}

function option(label, perform, disabled = false, selected = false) {
  const button = document.createElement('button');
  button.textContent = label;
  button.disabled = disabled;
  if (selected) {
    button.setAttribute('aria-pressed', true);
    const tick = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    const use = document.createElementNS(tick.namespaceURI, 'use');
    use.setAttribute('href', '#tick');
    tick.append(use);
    button.append(tick);
  }
  button.onclick = () => {
    dialog.close();
    perform();
  };
  $('content').append(button);
  return button;
}

$('dismiss').onclick = () => dialog.close();
dialog.onclick = event => {
  if (event.target !== dialog) return;
  const rect = dialog.getBoundingClientRect();
  if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
};

$('notes').onclick = () => {
  panel("What's new in " + version, 'Install this build (protocol 7) on both PCs and use the same damage setting.');
  paragraph('Boss fights', 'strong');
  paragraph('The host confirms hits and shares boss phases, attack order and animation timing.');
  paragraph('Deaths and revives', 'strong');
  paragraph('Health updates follow the hit. A second parry on the same ghost waits for the first revive to finish.');
  paragraph('Retries and knockouts', 'strong');
  paragraph('A restart clears old inputs. The host confirms wins and losses.');
};

$('appearance').onclick = () => {
  panel('Appearance', 'All themes stay dark. Use 1 for CupHeads or 2 for Indigo.');
  for (const [name, label] of Object.entries(themes)) {
    const row = option(label, () => {
      theme(name);
      $('appearance').focus({ preventScroll:true });
    }, false, name === document.body.dataset.skin);
    row.dataset.choice = name;
  }
};


function describe(result) {
  selection = result;
  const info = result?.state;
  const valid = !!info?.valid;
  $('directory').textContent = result?.dir || 'Choose a game folder…';
  $('browse').title = result?.dir ? 'Change folder · ' + result.dir : 'Find Cuphead';
  $('browse').setAttribute('aria-label', result?.dir ? 'Change game folder, currently ' + result.dir : 'Choose game folder');
  $('pluginDescription').textContent = info?.matches ? 'Multiplayer mod · ' + version : 'Multiplayer mod';
  if (!valid) {
    state('Find Cuphead', info?.message || 'Select the folder containing Cuphead.exe.', 'Choose folder…', 'folder');
    lamp('game', 'Not found', 'action');
    lamp('loader', 'Waiting', 'off');
    lamp('plugin', 'Waiting', 'off');
    return;
  }
  const legacy = info.legacy.length > 0;
  lamp('game', 'Found · ' + (info.arch === 'x64' ? '64-bit' : '32-bit'), 'ok');
  lamp('loader', info.hasLoader ? 'Ready' : info.hasCore ? 'Needs repair' : 'Will install', info.hasLoader ? 'ok' : 'action');
  lamp('plugin', !info.hasPlugin ? 'Will install' : !info.matches ? 'Files differ' : legacy ? 'Cleanup needed' : 'Up to date',
    info.matches && !legacy ? 'ok' : 'action');
  const message = legacy ? 'Close Cuphead. Setup will remove the old LiteNetLib.dll.' : 'Close Cuphead, then update on both PCs.';
  if (info.ready) state('Ready to play', 'Choose Multiplayer on the title screen.', 'Launch Cuphead', 'play');
  else if (!info.hasPlugin) state('Ready to install', legacy ? message : 'Close Cuphead before installing ' + version + '.', 'Install CupHeads', 'download');
  else if (!info.matches) state('Update available', message, 'Update to ' + version, 'download');
  else state('Repair needed', legacy ? message : 'Close Cuphead to restore the mod loader.', 'Repair installation', 'tools');
}

function controls(locked) {
  busy = locked;
  for (const id of ['primary','browse','options','verify','preview','appearance','notes']) $(id).disabled = locked;
  $('verify').disabled = locked || !selection?.state.valid;
  $('notes').hidden = locked && document.body.dataset.skin === 'arcade';
  document.querySelector('main').classList.toggle('busy', locked);
  if (!locked) {
    installing = false;
    $('bar').hidden = true;
    $('percent').hidden = true;
  }
}

function progress(number, message) {
  if (!installing) return;
  $('bar').hidden = $('percent').hidden = false;
  $('bar').value = number;
  $('percent').textContent = number + '%';
  $('detail').textContent = message;
  if (number === 15 && !selection.state.hasLoader) lamp('loader', 'Checking', 'action');
  if (number > 15) lamp('plugin', number < 92 ? 'Installing' : 'Verifying', 'action');
}

async function run(operation) {
  if (busy) return;
  const previous = document.activeElement;
  controls(true);
  try {
    await operation();
  } catch (error) {
    const message = error.message.replace(/^Error invoking remote method '[^']+': (Error: )?/, '');
    if (installing && selection?.dir) {
      try { describe({ dir: selection.dir, state: await api.verify(selection.dir) }); }
      catch { describe(null); }
    } else describe(selection);
    panel(installing ? 'Installation interrupted' : 'Could not continue', message);
    if (installing && selection?.state.valid) option('Try again', () => run(install));
    option('Close', () => {});
  } finally {
    controls(false);
    if (!dialog.open && previous instanceof HTMLButtonElement && document.activeElement === document.body)
      previous.focus({preventScroll:true});
  }
}

async function browse() {
  const result = await api.browse();
  if (result) describe(result);
}

async function install() {
  const { dir, state: info } = selection;
  installing = true;
  const title = info.ready ? 'Reinstalling' : !info.hasPlugin ? 'Installing' : !info.matches ? 'Updating' : 'Repairing';
  state(title, 'Checking the game…', title + '…', 'refresh');
  progress(0, 'Checking that Cuphead is closed…');
  const result = await api.install(dir);
  if (!result.ready) throw new Error('The files could not be verified. Check the installation before launching.');
  describe({ dir, state: result });
}

$('options').onclick = () => {
  panel('Settings', selection?.dir || 'No game folder selected.');
  option('Appearance…', () => $('appearance').click());
  option('Change game folder…', () => run(browse));
  option('Open folder in Explorer', () => run(() => api.open(selection.dir)), !selection?.state.valid);
  option('Open Steam', () => run(() => api.steam()));
  if (selection?.state.ready) option('Reinstall CupHeads', () => run(install));
};
$('verify').onclick = () => run(async () => {
  state('Checking files', 'Comparing your installation with ' + version + '…', 'Checking…', 'refresh');
  describe({ dir: selection.dir, state: await api.verify(selection.dir) });
  feedback('File check complete.');
});
$('browse').onclick = () => run(browse);
$('primary').onclick = () => run(async () => {
  if (!selection?.state.valid) return browse();
  if (!selection.state.ready) return install();
  await api.launch(selection.dir);
  if (!api.preview) feedback('Launch requested through Steam.');
});

function start(backend) {
  api = backend;
  api.onProgress(progress);
  busy = false;
  run(async () => {
    version = 'v' + await api.version();
    describe(await api.detect());
  });
}

try {
  const saved = localStorage.getItem('finish');
  if (Object.hasOwn(themes, saved)) theme(saved);
  if (localStorage.getItem('accent') === 'blue') finish(caps[1]);
} catch { /* Storage may be disabled in a file preview. */ }
controls(true);
state('Finding Cuphead', 'Checking your Steam libraries…', 'Checking…', 'refresh');
if (api) {
  start(api);
} else if (location.protocol === 'file:' && !navigator.userAgent.includes('Electron/')) {
  // The standalone browser demo lives outside the packaged app.
  const script = document.createElement('script');
  script.src = '../../design/installer/preview.js';
  script.onerror = () => { $('detail').textContent = 'Open CupHeads.exe to run setup.'; };
  document.head.append(script);
} else {
  $('headline').textContent = 'Setup unavailable';
  $('detail').textContent = 'Restart CupHeads.exe to reconnect to setup.';
}
