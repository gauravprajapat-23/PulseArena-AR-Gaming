// Local, offline PNG exports from the original vector sources. No store client.
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require('playwright');

(async () => {
  const root = path.resolve(__dirname, '../..');
  const out = path.join(root, 'local-evidence/artwork');
  await fs.mkdir(out, { recursive: true });
  const browser = await chromium.launch({ executablePath: process.env.CHROMIUM || undefined });
  try {
    const page = await browser.newPage({ offline: true, deviceScaleFactor: 1 });
    for (const [name, width, height] of [['icon', 512, 512], ['feature', 1024, 500]]) {
      const svg = await fs.readFile(path.join(root, 'docs/release/artwork', name + '.svg'));
      await page.setViewportSize({ width, height });
      // Render as an image, with scripts and external resources disabled.
      const data = await page.evaluate(async ({ source, width, height, alpha }) => {
        const image = new Image();
        image.src = 'data:image/svg+xml;base64,' + source;
        await image.decode();
        if (image.naturalWidth !== width || image.naturalHeight !== height)
          throw new Error('SVG dimensions do not match the required export');
        const canvas = document.createElement('canvas');
        canvas.width = width;
        canvas.height = height;
        canvas.getContext('2d', { alpha }).drawImage(image, 0, 0);
        if (alpha) return canvas.toDataURL().split(',')[1];
        document.body.style.margin = '0';
        document.body.replaceChildren(canvas);
      }, { source: svg.toString('base64'), width, height, alpha: name === 'icon' });
      const png = name === 'icon' ? Buffer.from(data, 'base64') : await page.screenshot();
      assert.equal(png.readUInt32BE(16), width);
      assert.equal(png.readUInt32BE(20), height);
      assert.equal(png[24], 8);
      assert.equal(png[25], name === 'icon' ? 6 : 2);
      if (name === 'icon') assert.ok(png.length <= 1024 * 1024);
      await fs.writeFile(path.join(out, name + '.png'), png);
      console.log(name, width, height, png[25] === 6 ? 'RGBA' : 'RGB', png.length, 'bytes');
    }
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
