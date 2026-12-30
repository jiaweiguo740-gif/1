import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const suiteRoot = path.resolve(__dirname, '..');
const buildScript = path.join(suiteRoot, 'tools', 'build-pet.ps1');
const exePath = path.join(suiteRoot, 'bin', 'StarPrismPet.exe');

test('build-pet.ps1 compiles StarPrismPet.exe offline and copies default rig assets', () => {
  assert.ok(fs.existsSync(buildScript), `Missing ${buildScript}`);
  const build = spawnSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', buildScript],
    { encoding: 'utf8', cwd: suiteRoot, timeout: 30000 }
  );
  assert.equal(build.status, 0, `Build failed:\n${build.stdout}\n${build.stderr}`);
  assert.ok(fs.existsSync(exePath), `Missing compiled ${exePath}`);
  assert.ok(
    fs.existsSync(path.join(suiteRoot, 'assets', 'default-rig', 'layer_body.png')),
    'Expected default rig layer_body.png copied to assets/default-rig'
  );
});

test('StarPrismPet.exe --self-test passes 106-slot catalog, loopback auth/size limits, atomic ThemeSync, and 5-lang i18n', () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-core-'));
  try {
    const res = spawnSync(exePath, ['--self-test', tmpDir], {
      encoding: 'utf8',
      cwd: suiteRoot,
      timeout: 20000,
    });
    assert.equal(res.status, 0, `Self-test failed:\n${res.stdout}\n${res.stderr}`);
    const reportPath = path.join(tmpDir, 'self-test-report.json');
    assert.ok(fs.existsSync(reportPath), 'Missing self-test-report.json');
    const report = JSON.parse(fs.readFileSync(reportPath, 'utf8'));

    assert.equal(report.ok, true);
    assert.equal(report.slotCount, 106);
    assert.ok(report.builtinActiveCount >= 20, `Expected >=20 built-in actions, got ${report.builtinActiveCount}`);
    assert.equal(report.mapThinking, 'thinking');
    assert.equal(report.mapCoding, 'coding');
    assert.equal(report.mapTerminal, 'terminal');
    assert.equal(report.mapError, 'oops');
    assert.equal(report.mapStop, 'celebrate');
    assert.equal(report.missingSpriteFallback, 'idle');

    assert.equal(report.badTokenStatus, 403);
    assert.equal(report.oversizeStatus, 413);
    assert.equal(report.validEventStatus, 200);
    assert.equal(report.receivedTokens, 12345);

    assert.equal(report.themeSyncOk, true);
    assert.equal(report.traversalBlocked, true);
    assert.equal(report.langsOk, true);
    assert.equal(report.hotReloadOk, true);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});
