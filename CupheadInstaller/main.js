'use strict';

const { app, BrowserWindow, ipcMain, dialog, shell, net, nativeTheme } = require('electron');
const path = require('node:path');
const fs = require('node:fs/promises');
const exec = require('node:util').promisify(require('node:child_process').execFile);
const { setup } = require('./setup');
const assets = path.join(app.isPackaged ? process.resourcesPath : __dirname, 'assets');
const { inspect, install } = setup(assets);
const approved = new Set();
let mainWindow;
let installing = false;

if (!app.requestSingleInstanceLock()) app.quit();
else app.whenReady().then(() => {
  nativeTheme.themeSource = 'dark';
  mainWindow = new BrowserWindow({
    title: 'CupHeads Setup',
    icon: path.join(assets, 'cupheads.ico'),
    width: 804, height: 650, minWidth: 590, minHeight: 478,
    useContentSize: true,
    autoHideMenuBar: true,
    backgroundColor: '#080910',
    show: false,
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });
  mainWindow.removeMenu();
  mainWindow.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));
  mainWindow.webContents.on('will-navigate', event => event.preventDefault());
  mainWindow.on('close', event => { if (installing) event.preventDefault(); });
  mainWindow.once('ready-to-show', () => mainWindow.show());
  mainWindow.loadFile(path.join(__dirname, 'renderer', 'index.html'));
});

app.on('second-instance', () => {
  if (mainWindow?.isMinimized()) mainWindow.restore();
  mainWindow?.focus();
});
app.on('window-all-closed', () => app.quit());

async function findGame() {
  const roots = new Set();
  const keys = [
    ['HKCU\\SOFTWARE\\Valve\\Steam', 'SteamPath'],
    ['HKLM\\SOFTWARE\\WOW6432Node\\Valve\\Steam', 'InstallPath'],
    ['HKLM\\SOFTWARE\\Valve\\Steam', 'InstallPath'],
  ];
  for (const [key, value] of keys) {
    try {
      const { stdout } = await exec('reg.exe', ['query', key, '/v', value], { windowsHide: true, timeout: 3000 });
      const match = stdout.match(/REG_SZ\s+(.+)/);
      if (match) roots.add(path.normalize(match[1].trim()));
    } catch { /* Steam may use any one of these keys. */ }
  }
  for (const base of [process.env['ProgramFiles(x86)'], process.env.ProgramFiles, app.getPath('home')])
    if (base) roots.add(path.join(base, 'Steam'));

  const libraries = new Set(roots);
  for (const root of roots) {
    try {
      const vdf = await fs.readFile(path.join(root, 'steamapps', 'libraryfolders.vdf'), 'utf8');
      for (const match of vdf.matchAll(/"path"\s+"([^"]+)"/gi))
        libraries.add(match[1].replace(/\\\\/g, '\\'));
    } catch { /* Missing library. */ }
  }
  for (const library of libraries) {
    const dir = path.join(library, 'steamapps', 'common', 'Cuphead');
    try {
      if (inspect(dir).valid) return dir;
    } catch { /* Inaccessible Steam library. */ }
  }
  return null;
}

async function running() {
  try {
    const { stdout } = await exec('tasklist.exe', ['/FI', 'IMAGENAME eq Cuphead.exe', '/NH'],
      { timeout: 8000, windowsHide: true });
    return /\bCuphead\.exe\b/i.test(stdout);
  } catch {
    throw new Error('Windows could not check whether Cuphead is running. Close the game and retry.');
  }
}

async function download(url) {
  const response = await net.fetch(url, { signal: AbortSignal.timeout(30000), credentials: 'omit' });
  if (!response.ok || !response.url.startsWith('https://'))
    throw new Error('Could not download BepInEx. Check your connection and retry.');
  return Buffer.from(await response.arrayBuffer());
}

function select(dir) {
  if (!dir) return null;
  const state = inspect(dir);
  if (state.valid) approved.add(dir);
  return { dir, state };
}

function checkSelection(dir) {
  if (!approved.has(dir)) throw new Error('Please select the Cuphead folder first.');
}

ipcMain.handle('get-app-version', () => app.getVersion());
ipcMain.handle('detect-cuphead', async () => select(await findGame()));
ipcMain.handle('browse-folder', async () => {
  const result = await dialog.showOpenDialog(mainWindow, {
    properties: ['openDirectory'], title: 'Choose the folder containing Cuphead.exe',
  });
  return result.canceled ? null : select(result.filePaths[0]);
});
ipcMain.handle('verify-install', (_, dir) => {
  checkSelection(dir);
  return inspect(dir);
});
ipcMain.handle('open-folder', async (_, dir) => {
  checkSelection(dir);
  if (!inspect(dir).valid) throw new Error('Choose the game folder again.');
  const error = await shell.openPath(dir);
  if (error) throw new Error(error);
});
ipcMain.handle('launch-steam', () => shell.openExternal('steam://open/main'));
ipcMain.handle('launch-cuphead', async (_, dir) => {
  checkSelection(dir);
  if (!inspect(dir).ready) throw new Error('Check your installation before launching.');
  if (!(await running())) await shell.openExternal('steam://rungameid/268910');
});
ipcMain.handle('install', async (event, dir) => {
  checkSelection(dir);
  if (installing) throw new Error('An installation is already running.');
  installing = true;
  try {
    const progress = (percent, message) => {
      mainWindow.setProgressBar(percent / 100);
      if (!event.sender.isDestroyed()) event.sender.send('install-progress', percent, message);
    };
    return await install(dir, { progress, running, download });
  } finally {
    installing = false;
    mainWindow.setProgressBar(-1);
  }
});
