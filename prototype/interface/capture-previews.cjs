'use strict';

// Private design references only. No camera, network, store or device access.
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');

const output = path.resolve(__dirname, '../../local-evidence/previews');
const label = 'Prototype · Internal review';
const viewport = { width: 1280, height: 720 };

const sheet = path.resolve(__dirname, '../../docs/release/preview-sheet.jpg');

// Regenerate the tracked contact sheet only on an explicit request.
async function writeSheet(browser, images) {
  const page = await browser.newPage({viewport: {width: 1600, height: 1800}, offline: true});
  const tiles = [...images.values()].map(({id, title, png}, i) => `
    <figure>
      <img alt="" src="data:image/png;base64,${png.toString('base64')}">
      <figcaption><b>0${i+1}</b>${title}<span>UI-${String(id).padStart(2, '0')}</span></figcaption>
    </figure>`).join('');
  await page.setContent(`<!doctype html><meta charset="utf-8"><style>
    * { box-sizing:border-box; margin:0 }
    body { font:22px system-ui,sans-serif; color:#f4f7fa }
    article { padding:52px; background:radial-gradient(ellipse at top left,#153c42,transparent 43%),#0b111c }
    header,figcaption { display:flex; align-items:center }
    header { gap:14px; font:bold 18px monospace; letter-spacing:2px; color:#64eddd }
    header:before { content:''; width:54px; height:6px; background:currentColor }
    header span { margin-left:auto; color:#ffbd72 }
    h1 { margin-top:24px; font-size:54px; line-height:1.1; letter-spacing:-2px }
    h1 span { color:#64eddd }
    p { margin:14px 0 36px; color:#c3cedd; line-height:1.45 }
    section { display:grid; grid-template-columns:1fr 1fr; gap:28px 32px }
    img { width:100%; display:block; border-radius:16px; outline:1px solid #44556b }
    figcaption { padding:14px 4px 0; gap:16px; font-weight:650 }
    figcaption b { font:bold 18px monospace; color:#64eddd }
    figcaption span { margin-left:auto; color:#a8b4c6; font:17px monospace; letter-spacing:1px }
  </style>
  <article>
    <header>AR-P10-03<span>INTERNAL ONLY</span></header>
    <h1>Pulse Arena AR <span>· Prototype review</span></h1>
    <p>Browser simulation with fictional data. No Android build, camera footage or device testing.</p>
    <section>${tiles}</section>
  </article>`);
  await page.evaluate(() => Promise.all([...document.images].map(img => img.decode())));
  const jpeg = await page.locator('article').screenshot({ type: 'jpeg', quality: 82 });
  await fs.writeFile(sheet, jpeg);
  console.log('Saved preview-sheet.jpg', jpeg.length, 'bytes');
}

(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.CHROMIUM || undefined,
    args: ['--disable-dev-shm-usage']
  });
  try {
    const page = await browser.newPage({
      viewport, deviceScaleFactor: 2, locale: 'en-IN',
      reducedMotion: 'reduce', offline: true
    });
    const errors = [];
    const images = new Map();
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto(pathToFileURL(path.join(__dirname, 'index.html')).href);
    // Keep the label out of the game controls. Only this browser session changes.
    await page.evaluate(text => {
      document.querySelector('.jump').style.display = 'none';
      const badge = document.createElement('strong');
      badge.id = 'review-label';
      badge.textContent = text;
      document.querySelector('header').append(badge);
    }, label);
    const tap = name => page.getByRole('button', { name, exact: true }).click();
    async function capture(id, file) {
      await page.mouse.move(0, 0);
      assert.equal(await page.inputValue('#picker'), String(id));
      assert.equal(await page.locator('#review-label').innerText(), label);
      assert.ok(await page.locator('#review-label').isVisible());
      const problems = await page.evaluate(async () => {
        await document.fonts.ready;
        const issues = [];
        if (document.documentElement.scrollWidth > innerWidth ||
            document.documentElement.scrollHeight > innerHeight) issues.push('viewport overflow');
        if (document.querySelector('dialog[open]')) issues.push('open modal');
        for (const el of document.querySelectorAll('#review-label, main button, main h1, main .chip, main .bay')) {
          const r = el.getBoundingClientRect();
          if (r.left < 0 || r.top < 0 || r.right > innerWidth || r.bottom > innerHeight ||
              el.scrollWidth > el.clientWidth + 1 ||
              (el.scrollHeight > el.clientHeight + 1 && getComputedStyle(el).overflowY !== 'visible'))
            issues.push(el.innerText || el.className);
        }
        return issues;
      });
      assert.deepEqual(problems, [], file + ' must fit in the frame');
      const png = await page.screenshot({ animations: 'disabled', type: 'png' });
      assert.equal(png.readUInt32BE(16), viewport.width * 2);
      assert.equal(png.readUInt32BE(20), viewport.height * 2);
      const title = await page.locator('#picker option:checked').innerText();
      images.set(file, {id, title: title.split(' · ')[1], png});
    }

    await page.getByRole('button', { name: 'Play as guest →' }).waitFor();
    await capture(2, '01-welcome.png');
    await tap('Play as guest →');
    await page.check('#adult');
    await tap('Save and continue');
    await tap('Allow in demo');
    await tap('Continue');
    await page.check('#safe');
    await tap('Enter arena');

    async function play(mode, id, file) {
      await tap('Play solo');
      await page.getByRole('button', { name: mode }).click();
      await tap('Scan table');
      await tap('Stabilize');
      await tap('Place');
      await tap('Pulse');
      if (file) await capture(id, file);
      await tap('Pulse');
      await tap('Pulse');
    }
    await play('Target Lab', 12, '02-target-lab.png');
    await tap('Home');
    await play('Drone Defense');
    await tap('Home');
    await play('Core Guardian', 14, '03-core-guardian.png');
    await tap('Progress');
    await tap('Claim +20');
    await tap('Milestones');
    await tap('Claim +15');
    await capture(26, '04-progress.png');
    await tap('Equipment');
    await tap('Vesper · Earned');
    await tap('Orbit · Earned');
    await tap('Nova · Earned');
    await capture(27, '05-equipment.png');
    await tap('‹ Back');
    await tap('‹ Back');
    await tap('Play together');
    await tap('Create room');
    await tap('Team Reactor');
    await tap('Open private room');
    await tap('Align marker');
    for (const mark of ['O', 'F', 'R', 'O again']) await tap('Mark ' + mark);
    await tap('Ready');
    await capture(18, '06-team-lobby.png');
    assert.deepEqual(errors, []);
    await fs.mkdir(output, { recursive: true });
    for (const [file, {png}] of images) {
      await fs.writeFile(path.join(output, file), png);
      console.log('Saved', file);
    }
    if (process.argv.includes('--sheet')) await writeSheet(browser, images);
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
