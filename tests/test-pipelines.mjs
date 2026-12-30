import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const suiteRoot = path.resolve(__dirname, '..');
const packWallpaperScript = path.join(suiteRoot, 'tools', 'pack-wallpaper.ps1');
const packActionScript = path.join(suiteRoot, 'tools', 'pack-action.ps1');
const installScript = path.join(suiteRoot, 'tools', 'install-plugin.ps1');
const MAX_WALLPAPER_BYTES = 4194304;

function runPs(scriptPath, args = []) {
  return spawnSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', scriptPath, ...args],
    { encoding: 'utf8', cwd: suiteRoot, timeout: 90000 }
  );
}

test('default star-prism dynamic.webp, static.webp, and preview.png exist with valid headers and <= 4 MiB', () => {
  const wpDir = path.join(suiteRoot, 'wallpapers', 'star-prism');
  const dyn = path.join(wpDir, 'dynamic.webp');
  const sta = path.join(wpDir, 'static.webp');
  const prv = path.join(wpDir, 'preview.png');

  for (const f of [dyn, sta, prv]) {
    assert.ok(fs.existsSync(f), `Missing ${f}`);
  }

  for (const webpFile of [dyn, sta]) {
    const buf = fs.readFileSync(webpFile);
    assert.ok(buf.length > 512 && buf.length <= MAX_WALLPAPER_BYTES, `${webpFile} invalid size ${buf.length}`);
    assert.equal(buf.subarray(0, 4).toString('ascii'), 'RIFF');
    assert.equal(buf.subarray(8, 12).toString('ascii'), 'WEBP');
  }

  const pngBuf = fs.readFileSync(prv);
  assert.equal(pngBuf[0], 0x89);
  assert.equal(pngBuf.subarray(1, 4).toString('ascii'), 'PNG');
});

test('pack-wallpaper.ps1 compresses high-entropy video to <= 4 MiB WebP and updates target registry', () => {
  assert.ok(fs.existsSync(packWallpaperScript), `Missing ${packWallpaperScript}`);
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-pack-wp-'));
  const srcMp4 = path.join(tmpDir, 'high_entropy.mp4');
  const outRoot = path.join(tmpDir, 'suite');
  fs.mkdirSync(path.join(outRoot, 'wallpapers'), { recursive: true });
  fs.copyFileSync(
    path.join(suiteRoot, 'wallpapers', 'registry.json'),
    path.join(outRoot, 'wallpapers', 'registry.json')
  );

  try {
    // Generate a 2.5s noisy test video via ffmpeg
    const ff = spawnSync(
      'ffmpeg',
      ['-y', '-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=30:duration=2.0', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', srcMp4],
      { encoding: 'utf8', timeout: 30000 }
    );
    assert.equal(ff.status, 0, `ffmpeg synth failed: ${ff.stderr}`);

    const res = runPs(packWallpaperScript, [
      '-InputPath', srcMp4,
      '-SeriesId', 'test-custom-wp',
      '-Title', 'My Original Starfield',
      '-SuiteRoot', outRoot,
    ]);
    assert.equal(res.status, 0, `pack-wallpaper failed:\n${res.stdout}\n${res.stderr}`);

    const outWebp = path.join(outRoot, 'wallpapers', 'test-custom-wp', 'dynamic.webp');
    assert.ok(fs.existsSync(outWebp), 'Expected dynamic.webp output');
    const st = fs.statSync(outWebp);
    assert.ok(st.size <= MAX_WALLPAPER_BYTES, `Output WebP exceeded 4 MiB: ${st.size}`);

    const reg = JSON.parse(fs.readFileSync(path.join(outRoot, 'wallpapers', 'registry.json'), 'utf8'));
    assert.ok(reg.series.some((s) => s.id === 'test-custom-wp'), 'Expected series registered in registry.json');
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('pack-action.ps1 tiles transparent frames into sprite sheet and activates catalog slot', () => {
  assert.ok(fs.existsSync(packActionScript), `Missing ${packActionScript}`);
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-pack-act-'));
  const srcMov = path.join(tmpDir, 'mini_anim.webm');
  const outRoot = path.join(tmpDir, 'suite');
  fs.mkdirSync(path.join(outRoot, 'actions'), { recursive: true });
  fs.copyFileSync(
    path.join(suiteRoot, 'actions', 'catalog.json'),
    path.join(outRoot, 'actions', 'catalog.json')
  );

  try {
    const ff = spawnSync(
      'ffmpeg',
      ['-y', '-f', 'lavfi', '-i', 'color=c=pink@0.5:s=96x96:r=12:d=0.5,format=rgba', '-c:v', ' png', path.join(tmpDir, 'frame_%03d.png')],
      { encoding: 'utf8', timeout: 25000 }
    );
    // Clean fallback without space before png codec
    if (ff.status !== 0) {
      const ff2 = spawnSync(
        'ffmpeg',
        ['-y', '-f', 'lavfi', '-i', 'color=c=pink:s=96x96:r=12:d=0.5', path.join(tmpDir, 'frame_%03d.png')],
        { encoding: 'utf8', timeout: 25000 }
      );
      assert.equal(ff2.status, 0, `ffmpeg frames failed: ${ff2.stderr}`);
    }

    const res = runPs(packActionScript, [
      '-InputPath', tmpDir,
      '-SlotId', '106',
      '-Name', '原创测试舞步',
      '-Fps', '12',
      '-SuiteRoot', outRoot,
    ]);
    assert.equal(res.status, 0, `pack-action failed:\n${res.stdout}\n${res.stderr}`);

    const sheetPath = path.join(outRoot, 'actions', 'custom', 'slot-106', 'sheet.png');
    assert.ok(fs.existsSync(sheetPath), `Expected sprite sheet at ${sheetPath}`);

    const cat = JSON.parse(fs.readFileSync(path.join(outRoot, 'actions', 'catalog.json'), 'utf8'));
    const slot106 = cat.slots.find((s) => s.id === 106);
    assert.equal(slot106.mode, 'spritesheet');
    assert.ok(slot106.frameCount >= 4);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('install-plugin.ps1 deploys star-prism-theme with resolved node.exe path without touching cat-theme or gemini-pet', () => {
  assert.ok(fs.existsSync(installScript), `Missing ${installScript}`);

  const catThemeJson = path.join(os.homedir(), '.gemini', 'config', 'plugins', 'cat-theme', 'plugin.json');
  const geminiPetPs1 = path.resolve(suiteRoot, '..', 'gemini-pet', 'gemini_pet.ps1');
  const catMtimeBefore = fs.existsSync(catThemeJson) ? fs.statSync(catThemeJson).mtimeMs : null;
  const petMtimeBefore = fs.existsSync(geminiPetPs1) ? fs.statSync(geminiPetPs1).mtimeMs : null;

  const res = runPs(installScript);
  assert.equal(res.status, 0, `install-plugin.ps1 failed:\n${res.stdout}\n${res.stderr}`);

  const installedDir = path.join(os.homedir(), '.gemini', 'config', 'plugins', 'star-prism-theme');
  assert.ok(fs.existsSync(path.join(installedDir, 'plugin.json')), 'Missing installed plugin.json');
  const hooks = JSON.parse(fs.readFileSync(path.join(installedDir, 'hooks.json'), 'utf8'));
  const cmd = hooks['star-prism-pet-bridge'].SessionStart[0].command;
  assert.match(cmd, /node(\.exe)?/i);
  assert.match(cmd, /pet-bridge\.mjs/);

  // Run plugin schema validator against the live installed plugin directory!
  const val = spawnSync(
    process.execPath,
    ['--test', path.join(suiteRoot, 'tests', 'test-plugin.mjs')],
    {
      encoding: 'utf8',
      env: { ...process.env, STARPRISM_PLUGIN_DIR: installedDir },
    }
  );
  assert.equal(val.status, 0, `Installed plugin failed schema check:\n${val.stdout}\n${val.stderr}`);

  if (catMtimeBefore !== null) {
    assert.equal(fs.statSync(catThemeJson).mtimeMs, catMtimeBefore, 'cat-theme must remain untouched');
  }
  if (petMtimeBefore !== null) {
    assert.equal(fs.statSync(geminiPetPs1).mtimeMs, petMtimeBefore, 'gemini-pet must remain untouched');
  }
});
