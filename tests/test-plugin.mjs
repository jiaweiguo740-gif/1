import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const pluginRoot = process.env.STARPRISM_PLUGIN_DIR
  || path.resolve(__dirname, '..', 'plugin-template');

const ALLOWED_PLUGIN_KEYS = new Set([
  'name',
  'displayName',
  'description',
  'logo',
  'version',
  'author',
  'homepage',
  'repository',
  'disabled',
  'suggestedPrompts',
]);

const RESERVED_LABELS = new Set([
  'Default', 'Catppuccin', 'Everforest', 'Gruvbox Material',
  'Default Light', 'Legacy Light', 'One Light', 'Solarized Light',
  'Default Dark', 'Legacy Dark', 'Dracula', 'Monokai', 'Nord',
  'One Dark Pro', 'Solarized Dark', 'Tokyo Night', 'Vesper',
]);

function parseHexRgb(hex) {
  assert.match(hex, /^#[0-9a-fA-F]{6}$/, `Expected opaque 6-digit hex, got ${hex}`);
  const r = parseInt(hex.slice(1, 3), 16) / 255;
  const g = parseInt(hex.slice(3, 5), 16) / 255;
  const b = parseInt(hex.slice(5, 7), 16) / 255;
  const lin = (c) => (c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4));
  return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
}

function contrastRatio(hexA, hexB) {
  const l1 = parseHexRgb(hexA);
  const l2 = parseHexRgb(hexB);
  const hi = Math.max(l1, l2);
  const lo = Math.min(l1, l2);
  return (hi + 0.05) / (lo + 0.05);
}

test('plugin.json follows official Antigravity manifest schema', () => {
  const manifestPath = path.join(pluginRoot, 'plugin.json');
  assert.ok(fs.existsSync(manifestPath), `Missing ${manifestPath}`);
  const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));

  assert.equal(manifest.name, 'star-prism-theme');
  assert.notEqual(manifest.name, 'cat-theme');
  for (const key of Object.keys(manifest)) {
    assert.ok(ALLOWED_PLUGIN_KEYS.has(key), `Unknown top-level plugin.json key: ${key}`);
  }
  assert.ok(typeof manifest.description === 'string' && manifest.description.length > 10);
  assert.ok(Array.isArray(manifest.suggestedPrompts) && manifest.suggestedPrompts.length === 3);

  const logoPath = path.join(pluginRoot, manifest.logo);
  assert.ok(fs.existsSync(logoPath), `Missing logo file ${logoPath}`);
});

test('themes/*.json obey size, opaque core seeds, WCAG AA contrast, and wallpaper constraints', () => {
  const themesDir = path.join(pluginRoot, 'themes');
  assert.ok(fs.existsSync(themesDir), `Missing ${themesDir}`);
  const files = fs.readdirSync(themesDir).filter((f) => f.endsWith('.json')).sort();
  assert.deepEqual(files, [
    'star-prism-crystal.json',
    'star-prism-dark.json',
    'star-prism-dawn.json',
  ]);

  const seenIds = new Set();
  for (const file of files) {
    const full = path.join(themesDir, file);
    const stat = fs.statSync(full);
    assert.ok(stat.size <= 65536, `${file} exceeds 64 KiB (${stat.size})`);

    const theme = JSON.parse(fs.readFileSync(full, 'utf8'));
    assert.ok(!seenIds.has(theme.id), `Duplicate theme id ${theme.id}`);
    seenIds.add(theme.id);
    assert.ok(!RESERVED_LABELS.has(theme.label), `Reserved theme label ${theme.label}`);
    assert.ok(theme.mode === 'dark' || theme.mode === 'light');

    const s = theme.seeds;
    assert.ok(s, `${file} missing seeds`);
    for (const coreKey of ['background', 'foreground', 'primary', 'primaryForeground', 'codeForeground']) {
      assert.match(s[coreKey], /^#[0-9a-fA-F]{6}$/, `${file} core seed ${coreKey} must be #rrggbb`);
    }

    assert.ok(
      contrastRatio(s.foreground, s.background) >= 4.5,
      `${file} foreground/background contrast < 4.5`
    );
    assert.ok(
      contrastRatio(s.primaryForeground, s.primary) >= 4.5,
      `${file} primaryForeground/primary contrast < 4.5`
    );
    assert.ok(
      contrastRatio(s.codeForeground, s.background) >= 3.0,
      `${file} codeForeground/background contrast < 3.0`
    );
    assert.ok(
      contrastRatio(s.link.slice(0, 7), s.background) >= 3.0,
      `${file} link/background contrast < 3.0`
    );
    assert.ok(
      contrastRatio(theme.syntax.comment, s.background) >= 3.0,
      `${file} syntax.comment/background contrast < 3.0`
    );

    assert.ok(theme.wallpapers && theme.wallpapers.home && theme.wallpapers.chat, `${file} missing wallpapers`);
    for (const surface of ['home', 'chat']) {
      const wp = theme.wallpapers[surface];
      assert.ok(!path.isAbsolute(wp.src) && !wp.src.includes('..'), `${file} invalid wallpaper src ${wp.src}`);
      assert.ok(wp.opacity > 0 && wp.opacity <= 1, `${file} invalid opacity ${wp.opacity}`);
      const wpPath = path.join(pluginRoot, wp.src);
      assert.ok(fs.existsSync(wpPath), `${file} missing wallpaper asset ${wpPath}`);
      const wpSize = fs.statSync(wpPath).size;
      if (wpPath.endsWith('.svg')) {
        assert.ok(wpSize <= 524288, `${wp.src} exceeds 512 KiB`);
        const xml = fs.readFileSync(wpPath, 'utf8');
        assert.match(xml, /<svg[^>]+xmlns="http:\/\/www\.w3\.org\/2000\/svg"/);
        assert.ok(!/<!DOCTYPE/i.test(xml), `${wp.src} must not contain DOCTYPE/DTD`);
        assert.ok(!/<script/i.test(xml), `${wp.src} must not contain <script>`);
        assert.match(xml, /prefers-reduced-motion:\s*reduce/, `${wp.src} must respect prefers-reduced-motion`);
      } else {
        assert.ok(wpSize <= 4194304, `${wp.src} exceeds 4 MiB`);
      }
    }
  }
});
