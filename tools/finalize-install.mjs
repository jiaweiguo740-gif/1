import fs from 'node:fs';
import path from 'node:path';

const [, , srcHooks, dstHooks, nodeExe, targetDir] = process.argv;

const cfg = JSON.parse(fs.readFileSync(srcHooks, 'utf8'));
const exactCmd = `"${nodeExe}" "./hooks/pet-bridge.mjs"`;
const grp = cfg['star-prism-pet-bridge'];

for (const k of ['SessionStart', 'PreInvocation', 'Stop']) {
  grp[k][0].command = exactCmd;
}
for (const k of ['PreToolUse', 'PostToolUse']) {
  grp[k][0].hooks[0].command = exactCmd;
}
fs.writeFileSync(dstHooks, JSON.stringify(cfg, null, 2) + '\n', 'utf8');

for (const tf of ['star-prism-dark.json', 'star-prism-crystal.json']) {
  const p = path.join(targetDir, 'themes', tf);
  const t = JSON.parse(fs.readFileSync(p, 'utf8'));
  t.wallpapers.home.src = 'assets/active-star-prism-dynamic-home.webp';
  fs.writeFileSync(p, JSON.stringify(t, null, 2) + '\n', 'utf8');
}
