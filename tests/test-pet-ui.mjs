import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const suiteRoot = path.resolve(__dirname, '..');
const buildScript = path.join(suiteRoot, 'tools', 'build-pet.ps1');
const exePath = path.join(suiteRoot, 'bin', 'StarPrismPet.exe');

function waitForFile(filePath, timeoutMs = 6000) {
  const start = Date.now();
  return new Promise((resolve, reject) => {
    const tick = () => {
      if (fs.existsSync(filePath)) {
        try {
          const text = fs.readFileSync(filePath, 'utf8');
          if (text.trim().endsWith('}')) return resolve(JSON.parse(text));
        } catch {
          // Wait for atomic write finish
        }
      }
      if (Date.now() - start > timeoutMs) {
        return reject(new Error(`Timed out waiting for ${filePath}`));
      }
      setTimeout(tick, 40);
    };
    tick();
  });
}

test('StarPrismPet.exe --smoke-test renders 60fps rig + sprite sheet, plays splash, reacts to live loopback event, and cleans up runtime.json', async () => {
  const build = spawnSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', buildScript],
    { encoding: 'utf8', cwd: suiteRoot, timeout: 30000 }
  );
  assert.equal(build.status, 0, `Build failed:\n${build.stdout}\n${build.stderr}`);

  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-ui-'));
  const reportPath = path.join(tmpDir, 'ui-smoke-report.json');
  const runtimePath = path.join(tmpDir, 'runtime.json');

  const child = spawn(exePath, ['--smoke-test', reportPath, runtimePath], {
    cwd: suiteRoot,
    stdio: ['ignore', 'pipe', 'pipe'],
  });

  let stderr = '';
  child.stderr.setEncoding('utf8');
  child.stderr.on('data', (d) => { stderr += d; });

  try {
    const rt = await waitForFile(runtimePath, 6000);
    assert.ok(rt.port > 0 && rt.token, 'Expected valid runtime.json');

    // Send live Stop event over loopback to switch active action to celebrate
    const body = JSON.stringify({
      event: 'Stop',
      modelName: 'Gemini Carbon',
      terminationReason: 'NO_TOOL_CALL',
      estimatedTokens: 28000,
    });

    const status = await new Promise((resolve, reject) => {
      const req = http.request(
        {
          hostname: '127.0.0.1',
          port: rt.port,
          path: '/event',
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            'Content-Length': Buffer.byteLength(body),
            'X-StarPrism-Token': rt.token,
          },
        },
        (res) => {
          res.resume();
          res.on('end', () => resolve(res.statusCode));
        }
      );
      req.on('error', reject);
      req.end(body);
    });
    assert.equal(status, 200);

    const exitCode = await new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        child.kill();
        reject(new Error(`StarPrismPet --smoke-test timed out. stderr=${stderr}`));
      }, 12000);
      child.on('close', (code) => {
        clearTimeout(timer);
        resolve(code);
      });
    });

    assert.equal(exitCode, 0, `Expected exit 0, stderr=${stderr}`);
    assert.ok(fs.existsSync(reportPath), 'Missing ui-smoke-report.json');
    const report = JSON.parse(fs.readFileSync(reportPath, 'utf8'));

    assert.equal(report.ok, true);
    assert.ok(report.framesRendered >= 10, `Expected >=10 rendered frames, got ${report.framesRendered}`);
    assert.equal(report.spriteSheetTested, true);
    assert.equal(report.splashShown, true);
    assert.equal(report.lastAction, 'celebrate');
    assert.equal(fs.existsSync(runtimePath), false, 'Expected runtime.json deleted on exit');
  } finally {
    try { child.kill(); } catch {}
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});
