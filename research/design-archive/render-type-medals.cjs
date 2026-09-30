const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

(async () => {
  const dir = __dirname;
  const fragment = fs.readFileSync(path.join(dir, 'pokemon-type-medals.html'), 'utf8');
  const browser = await chromium.launch({ headless: true, executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe' });
  const page = await browser.newPage({ viewport: { width: 800, height: 490 }, deviceScaleFactor: 2 });
  await page.setContent('<!doctype html><html><head><meta charset="utf-8"><style>:root{color-scheme:light}body{margin:0;padding:20px;background:#f5f0e8}.viz-carousel>section[hidden]{display:none}</style></head><body>' + fragment + '</body></html>');
  await page.locator('#pokechi-type-preview img').first().waitFor();
  await page.waitForFunction(() => [...document.images].filter(i => i.closest('section:not([hidden])')).every(i => i.complete && i.naturalWidth > 0));
  await page.locator('section[data-variant="유리구슬 + 타입명"] .dex').screenshot({ path: path.join(dir, 'pokemon-type-medals-a.png') });
  await page.locator('section[data-variant="유리구슬 + 타입명"]').evaluate(e => e.hidden = true);
  await page.locator('section[data-variant="카드 우측 메달"]').evaluate(e => e.hidden = false);
  await page.locator('section[data-variant="카드 우측 메달"] .dex').screenshot({ path: path.join(dir, 'pokemon-type-medals-b.png') });
  await browser.close();
})().catch(e => { console.error(e); process.exit(1); });
