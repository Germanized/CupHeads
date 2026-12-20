'use strict';

const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const AdmZip = require('adm-zip');

const hash = bytes => crypto.createHash('sha256').update(bytes).digest('hex');
const file = name => fs.statSync(name, { throwIfNoEntry: false })?.isFile() === true;

function child(root, relative) {
  if (!relative || path.isAbsolute(relative) || /(^|[\\/])\.\.([\\/]|$)|:/.test(relative))
    throw new Error('Invalid installation path.');
  const target = path.resolve(root, relative);
  if (!target.toLowerCase().startsWith(path.resolve(root).toLowerCase() + path.sep))
    throw new Error('Installation path is outside the selected folder.');
  return target;
}

// PE headers may start well past the first 512 bytes.
function architecture(exe) {
  const fd = fs.openSync(exe, 'r');
  try {
    const buf = Buffer.alloc(64);
    if (fs.readSync(fd, buf, 0, 64, 0) !== 64 || buf.readUInt16LE() !== 0x5a4d) return null;
    const offset = buf.readUInt32LE(60);
    if (fs.readSync(fd, buf, 0, 6, offset) !== 6 || buf.readUInt32LE() !== 0x4550) return null;
    return ({ 0x14c: 'x86', 0x8664: 'x64' })[buf.readUInt16LE(4)] || null;
  } finally {
    fs.closeSync(fd);
  }
}

function setup(assets) {
  const json = name => JSON.parse(fs.readFileSync(child(assets, name), 'utf8'));
  const manifest = json('install-manifest.json');
  const loader = json('bepinex.json');
  const plugin = dir => child(dir, path.join('BepInEx', 'plugins', manifest.pluginFolder));
  const source = name => child(assets, name);
  const core = ['BepInEx.dll', 'BepInEx.Preloader.dll', '0Harmony.dll', 'MonoMod.RuntimeDetour.dll'];

  function inspect(dir) {
    const invalid = { valid: false, ready: false, message: 'Choose the folder containing Cuphead.exe and Cuphead_Data.' };
    if (!dir || !path.isAbsolute(dir)) return invalid;
    const exe = child(dir, 'Cuphead.exe');
    if (!file(exe) || !file(child(dir, 'Cuphead_Data/Managed/Assembly-CSharp.dll'))) return invalid;
    const arch = architecture(exe);
    if (!arch) return { ...invalid, message: 'Cuphead.exe is not a supported Windows game executable.' };

    const hasCore = core.every(name => {
      const component = child(dir, 'BepInEx/core/' + name);
      return file(component) && architecture(component) !== null;
    });
    const config = child(dir, 'doorstop_config.ini');
    const dll = child(dir, 'winhttp.dll');
    const ini = file(config) ? fs.readFileSync(config, 'utf8') : '';
    const hasDoorstop = file(dll) && architecture(dll) === arch
      && /^\s*enabled\s*=\s*true\s*$/im.test(ini)
      && /^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx\.Preloader\.dll\s*$/im.test(ini);
    const hasLoader = hasCore && hasDoorstop;
    const folder = plugin(dir);
    const required = manifest.files.filter(item => item.required);
    const hasPlugin = required.every(item => file(child(folder, item.target)));
    const matches = hasPlugin && required.every(item => file(source(item.name))
      && hash(fs.readFileSync(source(item.name))) === hash(fs.readFileSync(child(folder, item.target))));
    const legacy = manifest.legacyCleanup.filter(name => file(child(folder, name)));
    return {
      valid: true, arch, hasCore, hasDoorstop, hasLoader, hasPlugin, matches, legacy,
      ready: hasLoader && matches && !legacy.length,
    };
  }

  async function loadArchive(arch, download) {
    const name = 'BepInEx_win_' + arch + '_' + loader.version + '.zip';
    const archive = file(source(name)) ? fs.readFileSync(source(name))
      : await download('https://github.com/BepInEx/BepInEx/releases/download/v' + loader.version + '/' + name);
    if (hash(archive) !== loader.sha256[arch])
      throw new Error('The BepInEx package failed verification. Get a fresh copy of the installer.');
    return new AdmZip(archive);
  }

  async function install(dir, { download, running, progress = () => {} }) {
    const state = inspect(dir);
    if (!state.valid) throw new Error(state.message);
    const checkClosed = async () => {
      if (await running()) throw new Error('Close Cuphead completely, then try again.');
    };
    await checkClosed();
    const changes = [];
    const folder = plugin(dir);
    for (const item of manifest.files) {
      const name = source(item.name);
      if (!file(name)) {
        if (item.required) throw new Error(item.name + ' is missing from the installer.');
        continue;
      }
      changes.push([child(folder, item.target), fs.readFileSync(name)]);
    }
    for (const name of state.legacy) changes.push([child(folder, name), null]);

    progress(15, state.hasLoader ? 'Keeping your existing BepInEx installation' : 'Checking the BepInEx package');
    if (!state.hasLoader) {
      const zip = await loadArchive(state.arch, download);
      for (const entry of zip.getEntries()) {
        if (entry.isDirectory || entry.entryName === 'changelog.txt') continue;
        changes.push([child(dir, entry.entryName), entry.getData()]);
      }
      await checkClosed();
    }

    // Keep a backup on the same volume until every write and final check succeeds.
    const temp = fs.mkdtempSync(path.join(dir, '.cupheads-'));
    const journal = [];
    let keepBackup = false;
    try {
      for (const [target, data] of changes) {
        const index = journal.length;
        const pending = path.join(temp, index + '.new');
        const backup = path.join(temp, index + '.old');
        fs.mkdirSync(path.dirname(target), { recursive: true });
        if (data) fs.writeFileSync(pending, data);
        const exists = fs.existsSync(target);
        if (exists) {
          if (!fs.lstatSync(target).isFile()) throw new Error('Expected a regular file at ' + target);
          fs.copyFileSync(target, backup);
        }
        if (data) fs.renameSync(pending, target);
        else if (exists) fs.unlinkSync(target);
        journal.push({ target, backup, exists });
        progress(25 + Math.round(60 * journal.length / changes.length), 'Updating ' + path.basename(target));
      }
      progress(92, 'Verifying game files and mod version');
      const result = inspect(dir);
      if (!result.ready) throw new Error('The installed files failed verification.');
      return result;
    } catch (err) {
      const failures = [];
      for (const { target, backup, exists } of journal.reverse()) {
        try {
          if (exists) fs.renameSync(backup, target);
          else fs.rmSync(target, { force: true });
        } catch {
          failures.push(target);
        }
      }
      if (failures.length) {
        keepBackup = true;
        throw new Error(err.message + '\nCould not restore ' + failures.join(', ') + '. Backups remain in ' + temp);
      }
      throw err;
    } finally {
      if (!keepBackup) {
        try { fs.rmSync(temp, { recursive: true, force: true }); }
        catch (err) { console.warn('Could not clean the temporary installer folder', err.message); }
      }
    }
  }

  return { inspect, install };
}

module.exports = { setup, architecture, child };
