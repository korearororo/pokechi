const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const types = [
  'normal', 'fighting', 'flying', 'poison', 'ground', 'rock',
  'bug', 'ghost', 'steel', 'fire', 'water', 'grass',
  'electric', 'psychic', 'ice', 'dragon', 'dark', 'fairy'
];

(async () => {
  const output = path.join(__dirname, '..', 'assets', 'type-icons');
  fs.mkdirSync(output, { recursive: true });
  const browser = await chromium.launch({
    headless: true,
    executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe'
  });
  try {
    const page = await browser.newPage();
    for (const type of types) {
      const url = `https://cdn.jsdelivr.net/gh/duiker101/pokemon-type-svg-icons@master/icons/${type}.svg`;
      const response = await fetch(url);
      if (!response.ok) throw new Error(`${type}: HTTP ${response.status}`);
      const svg = await response.text();
      const png = await page.evaluate(async source => {
        const image = new Image();
        image.src = 'data:image/svg+xml;base64,' + btoa(source);
        await image.decode();
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = 64;
        const context = canvas.getContext('2d');
        context.drawImage(image, 4, 4, 56, 56);
        return canvas.toDataURL('image/png').split(',')[1];
      }, svg);
      fs.writeFileSync(path.join(output, `${type}.png`), Buffer.from(png, 'base64'));
    }
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exit(1); });
