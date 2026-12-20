'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
const os = require('node:os');
const crypto = require('node:crypto');
const AdmZip = require('adm-zip');
const { setup, child } = require('../setup');

function exe(arch) {
  const data = Buffer.alloc(1030);
  data.writeUInt16LE(0x5a4d);
  data.writeUInt32LE(1024, 60);
  data.writeUInt32LE(0x4550, 1024);
  data.writeUInt16LE(arch === 'x64' ? 0x8664 : 0x14c, 1028);
  return data;
}

function fixture(t, arch = 'x64') {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'cupheads-test-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const assets = path.join(root, 'assets');
  const game = path.join(root, 'game');
  const plugin = path.join(game, 'BepInEx/plugins/CupheadOnline');
  fs.mkdirSync(assets);
  fs.mkdirSync(plugin, { recursive: true });
  fs.mkdirSync(path.join(game, 'Cuphead_Data/Managed'), { recursive: true });
  fs.writeFileSync(path.join(game, 'Cuphead.exe'), exe(arch));
  fs.writeFileSync(path.join(game, 'Cuphead_Data/Managed/Assembly-CSharp.dll'), 'test');
  fs.copyFileSync(path.join(__dirname, '../assets/install-manifest.json'), path.join(assets, 'install-manifest.json'));
  fs.writeFileSync(path.join(assets, 'CupheadOnline.dll'), 'current');
  const zip = new AdmZip();
  for (const name of ['BepInEx.dll', 'BepInEx.Preloader.dll', '0Harmony.dll', 'MonoMod.RuntimeDetour.dll'])
    zip.addFile('BepInEx/core/' + name, exe('x86'));
  zip.addFile('winhttp.dll', exe(arch));
  zip.addFile('doorstop_config.ini', Buffer.from('enabled=true\ntarget_assembly=BepInEx\\core\\BepInEx.Preloader.dll'));
  const blob = zip.toBuffer();
  const archive = path.join(assets, 'BepInEx_win_' + arch + '_test.zip');
  fs.writeFileSync(archive, blob);
  fs.writeFileSync(path.join(assets, 'bepinex.json'), JSON.stringify({
    version: 'test', sha256: { [arch]: crypto.createHash('sha256').update(blob).digest('hex') },
  }));
  return { ...setup(assets), game, plugin, archive, blob, assets };
}

const closed = { running: async () => false };

for (const arch of ['x86', 'x64']) {
  test('clean offline install, repair and verify on ' + arch, async t => {
    const { game, plugin, inspect, install, archive } = fixture(t, arch);
    assert.equal(inspect(game).arch, arch);
    fs.writeFileSync(path.join(plugin, 'LiteNetLib.dll'), 'old');
    assert.equal((await install(game, closed)).ready, true);
    assert.equal(fs.existsSync(path.join(plugin, 'LiteNetLib.dll')), false);
    fs.writeFileSync(path.join(game, 'BepInEx/core/0Harmony.dll'), 'MZ');
    assert.equal(inspect(game).ready, false);
    assert.equal((await install(game, closed)).ready, true);
    fs.writeFileSync(path.join(plugin, 'CupheadOnline.dll'), 'older build');
    assert.equal(inspect(game).ready, false);
    fs.unlinkSync(archive);
    assert.equal((await install(game, closed)).ready, true);
    fs.unlinkSync(path.join(game, 'BepInEx/core/0Harmony.dll'));
    assert.equal(inspect(game).hasLoader, false);
  });
}

test('missing bundle downloads only the pinned archive, and rejects corrupt bytes', async t => {
  const { game, inspect, install, archive, blob } = fixture(t);
  fs.unlinkSync(archive);
  await assert.rejects(install(game, { ...closed, download: async () => Buffer.from('invalid') }), /failed verification/);
  assert.equal(inspect(game).hasPlugin, false);
  await install(game, { ...closed, download: async url => {
    assert.match(url, /^https:\/\/github\.com\/BepInEx\/BepInEx\/releases\/download\/vtest\/BepInEx_win_x64_test\.zip$/);
    return blob;
  } });
  assert.equal(inspect(game).ready, true);
});

test('rollback restores overwritten and deleted files after partial installation', async t => {
  const { game, plugin, install } = fixture(t);
  const mod = path.join(plugin, 'CupheadOnline.dll');
  const old = path.join(plugin, 'LiteNetLib.dll');
  fs.writeFileSync(mod, 'original');
  fs.writeFileSync(old, 'legacy');
  await assert.rejects(install(game, { ...closed, progress: n => {
    if (n === 92) throw new Error('simulated failure');
  } }), /simulated failure/);
  assert.equal(fs.readFileSync(mod, 'utf8'), 'original');
  assert.equal(fs.readFileSync(old, 'utf8'), 'legacy');
  assert.equal(fs.existsSync(path.join(game, 'winhttp.dll')), false);
  assert.ok(!fs.readdirSync(game).some(name => name.startsWith('.cupheads-')));
});

test('refuses an open game, missing required bundle and invalid game paths', async t => {
  const { game, inspect, install, assets } = fixture(t);
  await assert.rejects(install(game, { running: async () => true }), /Close Cuphead/);
  fs.unlinkSync(path.join(assets, 'CupheadOnline.dll'));
  await assert.rejects(install(game, closed), /missing/);
  fs.writeFileSync(path.join(game, 'Cuphead.exe'), 'not a game');
  assert.equal(inspect(game).valid, false);
  assert.throws(() => child(game, '../elsewhere'));
  assert.throws(() => child(game, path.resolve(os.tmpdir())));
  assert.equal(fs.existsSync(path.join(game, 'winhttp.dll')), false);
});
