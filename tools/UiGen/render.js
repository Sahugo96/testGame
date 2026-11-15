// Renders tools/UiGen/svg/*.svg into transparent PNG sprites of the Unity project.
// Run after skin.py:  node tools/UiGen/render.js
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const SVG_ROOT = path.join(__dirname, 'svg');
const OUT_ROOT = path.join(__dirname, '..', '..', 'My project', 'Assets', '_Project', 'Resources', 'UI');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  fs.mkdirSync(OUT_ROOT, { recursive: true });
  let count = 0;
  for (const file of fs.readdirSync(SVG_ROOT).sort()) {
    if (!file.endsWith('.svg')) continue;
    const svg = fs.readFileSync(path.join(SVG_ROOT, file), 'utf8');
    const width = Number(/width="(\d+)"/.exec(svg)[1]);
    const height = Number(/height="(\d+)"/.exec(svg)[1]);
    await page.setViewportSize({ width, height });
    await page.setContent(`<html><body style="margin:0;background:transparent">${svg}</body></html>`);
    await page.screenshot({ path: path.join(OUT_ROOT, file.slice(0, -4) + '.png'), omitBackground: true, clip: { x: 0, y: 0, width, height } });
    count++;
  }
  await browser.close();
  console.log(`${count} sprites rendered to ${OUT_ROOT}`);
})();
