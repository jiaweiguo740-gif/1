import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import http from 'node:http';
import net from 'node:net';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const suiteRoot = path.resolve(__dirname, '..');
const bridgeScript = path.join(suiteRoot, 'plugin-template', 'hooks', 'pet-bridge.mjs');
const hooksJsonPath = path.join(suiteRoot, 'plugin-template', 'hooks.json');

function runBridge(stdinText, envExtra = {}) {
  const t0 = Date.now();
  return new Promise((resolve, reject) => {
    const child = spawn(process.execPath, [bridgeScript], {
      env: { ...process.env, ...envExtra },
      stdio: ['pipe', 'pipe', 'pipe'],
    });
    let stdout = '';
    let stderr = '';
    child.stdout.setEncoding('utf8');
    child.stderr.setEncoding('utf8');
    child.stdout.on('data', (d) => { stdout += d; });
    child.stderr.on('data', (d) => { stderr += d; });
    child.on('error', reject);
    child.on('close', (status) => {
      resolve({ status, stdout, stderr, elapsedMs: Date.now() - t0 });
    });
    child.stdin.end(stdinText);
  });
}

test('hooks.json matches official Antigravity flat vs matcher-grouped contract', () => {
  assert.ok(fs.existsSync(hooksJsonPath), `Missing ${hooksJsonPath}`);
  const cfg = JSON.parse(fs.readFileSync(hooksJsonPath, 'utf8'));
  const group = cfg['star-prism-pet-bridge'];
  assert.ok(group, 'Expected star-prism-pet-bridge hook entry');

  for (const flatEvent of ['SessionStart', 'PreInvocation', 'Stop']) {
    assert.ok(Array.isArray(group[flatEvent]) && group[flatEvent].length === 1, `${flatEvent} must be flat array`);
    assert.equal(typeof group[flatEvent][0].command, 'string');
  }
  for (const matchedEvent of ['PreToolUse', 'PostToolUse']) {
    assert.ok(Array.isArray(group[matchedEvent]) && group[matchedEvent].length === 1);
    assert.equal(group[matchedEvent][0].matcher, '*');
    assert.ok(Array.isArray(group[matchedEvent][0].hooks) && group[matchedEvent][0].hooks.length === 1);
    assert.equal(typeof group[matchedEvent][0].hooks[0].command, 'string');
  }
});

test('pet-bridge.mjs forwards authenticated event with transcript token estimate and prints {}', async () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-hook-'));
  const transcriptPath = path.join(tmpDir, 'transcript.jsonl');
  fs.writeFileSync(transcriptPath, 'x'.repeat(32000), 'utf8');

  let receivedHeaders = null;
  let receivedBody = null;

  const server = http.createServer((req, res) => {
    receivedHeaders = req.headers;
    let body = '';
    req.on('data', (c) => { body += c; });
    req.on('end', () => {
      receivedBody = JSON.parse(body);
      res.writeHead(200, { 'Content-Type': 'application/json' });
      res.end('{"ok":true}');
    });
  });

  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = server.address().port;
  const runtimePath = path.join(tmpDir, 'runtime.json');
  fs.writeFileSync(runtimePath, JSON.stringify({ port, token: 'secret-tok-123' }), 'utf8');

  try {
    const payload = JSON.stringify({
      hookEventName: 'PreToolUse',
      conversationId: 'conv-abc',
      modelName: 'Gemini Carbon',
      transcriptPath,
      toolCall: { id: 't1', name: 'edit_file', args: {} },
    });
    const res = await runBridge(payload, { STARPRISM_RUNTIME_PATH: runtimePath });
    assert.equal(res.status, 0);
    assert.equal(res.stdout.trim(), '{}');
    assert.ok(receivedBody, 'Expected server to receive POST');
    assert.equal(receivedHeaders['x-starprism-token'], 'secret-tok-123');
    assert.equal(receivedBody.event, 'PreToolUse');
    assert.equal(receivedBody.toolName, 'edit_file');
    assert.equal(receivedBody.transcriptBytes, 32000);
    assert.equal(receivedBody.estimatedTokens, 10000);
  } finally {
    server.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('pet-bridge.mjs fails open cleanly when pet is offline', async () => {
  const res = await runBridge(
    JSON.stringify({ hookEventName: 'PreInvocation', modelName: 'auto' }),
    { STARPRISM_RUNTIME_PATH: path.join(os.tmpdir(), 'nonexistent-runtime-99999.json') }
  );
  assert.equal(res.status, 0);
  assert.equal(res.stdout.trim(), '{}');
  assert.ok(res.elapsedMs < 1500, `Expected fast offline exit, took ${res.elapsedMs}ms`);
});

test('pet-bridge.mjs aborts hung TCP server at 150ms and fails open', async () => {
  const sockets = [];
  const hungServer = net.createServer((sock) => {
    sock.on('error', () => {});
    sockets.push(sock);
  });
  await new Promise((resolve) => hungServer.listen(0, '127.0.0.1', resolve));
  const port = hungServer.address().port;
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'sp-hung-'));
  const runtimePath = path.join(tmpDir, 'runtime.json');
  fs.writeFileSync(runtimePath, JSON.stringify({ port, token: 'tok' }), 'utf8');

  try {
    const res = await runBridge(
      JSON.stringify({ hookEventName: 'Stop', terminationReason: 'NO_TOOL_CALL' }),
      { STARPRISM_RUNTIME_PATH: runtimePath }
    );
    assert.equal(res.status, 0);
    assert.equal(res.stdout.trim(), '{}');
    assert.ok(res.elapsedMs < 1800, `Expected ~150ms abort, took ${res.elapsedMs}ms`);
  } finally {
    for (const s of sockets) s.destroy();
    hungServer.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('pet-bridge.mjs fails open on malformed stdin or missing transcriptPath', async () => {
  const res = await runBridge('{broken-json', {
    STARPRISM_RUNTIME_PATH: path.join(os.tmpdir(), 'missing-rt.json'),
  });
  assert.equal(res.status, 0);
  assert.equal(res.stdout.trim(), '{}');
});
