// Abre o ninscroll.app real com a extensão e confere o ciclo completo com o navegador minimizado.
// Uso: node tests-extensao/testar.js [pasta das capturas]   (precisa de Playwright, xdotool e uma tela com gerenciador de janelas)
const {chromium} = require('playwright');
const {execSync} = require('child_process');
const assert = require('assert');
const path = require('path');
(async () => {
  const ext = path.join(__dirname, '..', 'extensao'), fotos = process.argv[2];
  const proxy = process.env.HTTPS_PROXY ? {server: process.env.HTTPS_PROXY} : undefined;
  const c = await chromium.launchPersistentContext('', {headless: false, proxy, viewport: null, args: ['--disable-extensions-except=' + ext, '--load-extension=' + ext]});
  try {
    const p = await c.newPage(), erros = [];
    p.on('pageerror', e => erros.push(e.message));
    await p.goto('https://ninscroll.app/bosses');
    await p.waitForSelector('.bt-busca');
    const [w] = await Promise.all([c.waitForEvent('page'), p.click('#bt-janelinha')]);
    w.on('pageerror', e => erros.push(e.message));

    // Daqui em diante, nada mais é feito na aba do site: o navegador fica minimizado.
    const cdp = await c.newCDPSession(p), {windowId} = await cdp.send('Browser.getWindowForTarget');
    await cdp.send('Browser.setWindowBounds', {windowId, bounds: {windowState: 'minimized'}});
    await w.waitForTimeout(1000);
    const {bounds} = await cdp.send('Browser.getWindowBounds', {windowId});
    console.log('navegador:', bounds.windowState, '| aba:', await p.evaluate(() => document.visibilityState), '| janelinha:', await w.evaluate(() => document.visibilityState));

    for (const nome of ['Gafuki', 'Kiritomo']) { await w.fill('#busca', nome); await w.press('#busca', 'Enter'); }
    assert.equal(await w.locator('.b').count(), 2, 'dois bosses adicionados pela janelinha');
    const linha = id => w.locator(`.b[data-id="${id}"]`), seg = async l => (await l.textContent()).split(':').reduce((t, n) => t * 60 + +n, 0);
    const gafuki = linha('gafuki'), kiritomo = linha('kiritomo');
    await gafuki.locator('.matei').click();
    await kiritomo.locator('.matei').click();
    const t0 = Date.now();
    await w.waitForTimeout(3000);
    const a = await seg(gafuki.locator('.t'));
    assert.ok(a >= 594 && a <= 598, 'Gafuki conta de 10 min: ' + a);
    if (fotos) execSync(`import -window root ${fotos}/tela.png`);

    // Kiritomo renasce em 15 s, com a aba escondida o tempo todo.
    await w.waitForFunction(() => document.querySelector('.b[data-id="kiritomo"] .t').textContent === 'Nasceu', null, {timeout: 20000});
    const levou = (Date.now() - t0) / 1000;
    assert.ok(levou > 14 && levou < 16.5, 'Kiritomo nasceu em ' + levou);
    console.log('Kiritomo nasceu em', levou.toFixed(1), 's');

    // Atalho global de verdade, com o foco fora do navegador. Vale para o último boss marcado.
    assert.match(await w.locator('#dica').textContent(), /Kiritomo/);
    execSync('xdotool key ctrl+shift+1');
    await w.waitForTimeout(700);
    const atalho = await kiritomo.locator('.t').textContent();
    console.log('depois do atalho:', atalho);
    assert.match(atalho, /^0:1\d$/, 'o atalho reinicia o tempo');

    await kiritomo.locator('.tirar').click();
    assert.equal(await w.locator('.b').count(), 1, 'tirar da lista');
    assert.deepEqual(erros, []);
    console.log('ok');
  } finally { await c.close(); }
})().catch(e => { console.error('FALHOU:', e.message); process.exit(1); });
