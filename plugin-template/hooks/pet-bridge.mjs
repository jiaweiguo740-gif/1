import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';

let finished = false;
function finish() {
  if (finished) return;
  finished = true;
  try {
    process.stdout.write('{}\n');
  } catch {
    // Ignore stdout pipe issues
  }
  process.exit(0);
}

// Hard wall-clock safety net so we never block the Antigravity agent loop
const hardTimer = setTimeout(finish, 155);
hardTimer.unref();

function resolveRuntimePath() {
  if (process.env.STARPRISM_RUNTIME_PATH) {
    return process.env.STARPRISM_RUNTIME_PATH;
  }
  const localAppData = process.env.LOCALAPPDATA
    || path.join(os.homedir(), 'AppData', 'Local');
  return path.join(localAppData, 'StarPrismSuite', 'runtime.json');
}

async function main() {
  let rawInput = '';
  try {
    rawInput = fs.readFileSync(0, 'utf8');
  } catch {
    return finish();
  }

  let input = {};
  try {
    input = rawInput.trim() ? JSON.parse(rawInput) : {};
  } catch {
    return finish();
  }

  const runtimePath = resolveRuntimePath();
  if (!fs.existsSync(runtimePath)) {
    return finish();
  }

  let runtime = null;
  try {
    runtime = JSON.parse(fs.readFileSync(runtimePath, 'utf8'));
  } catch {
    return finish();
  }

  const port = Number(runtime && runtime.port);
  const token = String((runtime && runtime.token) || '');
  if (!Number.isInteger(port) || port <= 0 || port > 65535 || !token) {
    return finish();
  }

  let transcriptBytes = 0;
  let estimatedTokens = 0;
  if (typeof input.transcriptPath === 'string' && input.transcriptPath.length > 0) {
    try {
      const st = fs.statSync(input.transcriptPath);
      if (st.isFile()) {
        transcriptBytes = st.size;
        estimatedTokens = Math.round(transcriptBytes / 3.2);
      }
    } catch {
      // Transcript not created yet or inaccessible
    }
  }

  const body = JSON.stringify({
    event: String(input.hookEventName || 'Unknown'),
    conversationId: String(input.conversationId || ''),
    modelName: String(input.modelName || 'auto'),
    toolName: String((input.toolCall && input.toolCall.name) || ''),
    hasError: Boolean(input.error),
    terminationReason: String(input.terminationReason || ''),
    transcriptBytes,
    estimatedTokens,
    timestamp: new Date().toISOString(),
  });

  const req = http.request(
    {
      hostname: '127.0.0.1',
      port,
      path: '/event',
      method: 'POST',
      headers: {
        'Content-Type': 'application/json; charset=utf-8',
        'Content-Length': Buffer.byteLength(body),
        'X-StarPrism-Token': token,
        Connection: 'close',
      },
      timeout: 140,
    },
    (res) => {
      res.resume();
      res.on('end', finish);
      res.on('error', finish);
    }
  );

  req.on('timeout', () => {
    req.destroy();
    finish();
  });
  req.on('error', finish);
  req.end(body);
}

main().catch(finish);
