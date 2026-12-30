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

test('StarPrismPet.exe --smoke-test-orbs instantiates 4 radial orbs, opens all 4 frosted panels, switches i18n language, previews slot, and updates context HUD', () => {
  const build = spawnSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', buildScript],
    { encoding: 'utf8', cwd: suiteRoot, timeout: 30000 }
  );
  assert.equal(build.status, 0, `Build failed:\n${build.stdout}\n${build.stderr}`);

  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-orbs-'));
  const reportPath = path.join(tmpDir, 'orbs-report.json');

  try {
    const res = spawnSync(exePath, ['--smoke-test-orbs', reportPath], {
      encoding: 'utf8',
      cwd: suiteRoot,
      timeout: 20000,
    });
    assert.equal(res.status, 0, `Orb smoke test failed:\n${res.stdout}\n${res.stderr}`);
    assert.ok(fs.existsSync(reportPath), 'Missing orbs-report.json');
    const report = JSON.parse(fs.readFileSync(reportPath, 'utf8'));

    assert.equal(report.ok, true);
    assert.equal(report.orbCount, 4);
    assert.equal(report.panelsOpenedCount, 4);
    assert.equal(report.jaLangApplied, true);
    assert.equal(report.enLangApplied, true);
    assert.equal(report.selectedActionKey, 'violin');
    assert.match(report.contextReadout, /64,000/);
    assert.match(report.contextReadout, /12\.5%/);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});
