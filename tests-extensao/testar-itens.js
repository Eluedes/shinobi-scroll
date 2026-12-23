// Confere a busca de itens da janelinha contra o catálogo real do ninscroll.app, com o navegador minimizado.
// Uso: node tests-extensao/testar-itens.js [pasta das capturas]
const {chromium} = require('playwright');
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
    const {entries} = await p.evaluate(() => fetch('/dados/catalogo.json').then(r => r.json()));
    const [w] = await Promise.all([c.waitForEvent('page'), p.click('#bt-janelinha')]);
    w.on('pageerror', e => erros.push(e.message));
    const cdp = await c.newCDPSession(p), {windowId} = await cdp.send('Browser.getWindowForTarget');
    await cdp.send('Browser.setWindowBounds', {windowId, bounds: {windowState: 'minimized'}});

    await w.click('#abas button:nth-child(2)');
    await w.waitForSelector('#item-tela p:has-text("Digite o nome")');
    const tela = w.locator('#item-tela');
    const abrir = async (texto, id) => {
      await w.fill('#item-busca', texto);
      await w.locator(`.item[data-item="${id}"]`).click();
      return tela.innerText();
    };
    const foto = nome => fotos ? w.waitForTimeout(500).then(() => w.screenshot({path: `${fotos}/${nome}.png`})) : null;
    const acha = (cat, id) => entries.find(e => e.category === cat && e.id === id), nome = e => e.name.pt || e.name.en;

    // Drop: todos os monstros, com a chance e os mapas do catálogo.
    let t = await abrir('cocoon', 'cocoon');
    const drops = acha('items', 'cocoon').links.filter(l => l.label === 'droppedBy');
    assert.ok(drops.length);
    for (const l of drops) {
      const m = acha(l.category, l.id);
      assert.ok(t.includes(nome(m)), nome(m));
      assert.ok(t.includes(l.chance.toLocaleString('pt-BR') + '%'));
      for (const lugar of (m.links ?? []).filter(x => x.label === 'locatedIn')) assert.ok(t.includes(nome(acha('places', lugar.id))), lugar.id);
    }
    await foto('drop');

    // Craft: ofício, nível e quantidades. Clicar no ingrediente abre a origem dele, e Voltar retorna.
    t = await abrir('katana de sangue', 'blood-katana');
    assert.match(t, /Craft\s+Fūinjutsu nível 5/);
    const receita = acha('items', 'blood-katana').recipes[0];
    assert.equal(await tela.locator('.item').count(), receita.ingredients.length);
    for (const g of receita.ingredients) assert.ok((await tela.locator(`.item[data-item="${g.id}"]`).innerText()).includes(g.qty + '×'), g.id);
    await foto('craft');
    await tela.locator('.item[data-item="puppet-pieces-limb"]').click();
    assert.match(await tela.innerText(), /Quem dropa/);
    await tela.locator('.voltar').click();
    assert.match(await tela.innerText(), /Craft/);
    await tela.locator('.voltar').click();
    assert.ok(await tela.locator('.item[data-item="blood-katana"]').count(), 'volta para a lista');
    await foto('lista');

    // Coleta, busca sem acento e nome inexistente.
    t = await abrir('copper ore', 'copper-ore');
    assert.match(t, /Coleta/);
    await w.fill('#item-busca', 'tunica');
    assert.match(await tela.innerText(), /Túnica/i);
    await w.fill('#item-busca', 'zzzz');
    assert.match(await tela.innerText(), /Nenhum item/);

    // Todos os itens do catálogo abrem sem erro.
    const nomes = entries.filter(e => e.category === 'items');
    const falhas = await w.evaluate(async lista => {
      const busca = document.getElementById('item-busca'), tela = document.getElementById('item-tela'), ruins = [];
      let abertos = 0;
      for (const [id, n] of lista) {
        busca.value = n;
        busca.dispatchEvent(new Event('input'));
        const b = [...tela.querySelectorAll('.item')].find(x => x.dataset.item === id);
        if (!b) { ruins.push(id + ' não achado'); continue; }
        b.click();
        if (!tela.querySelector('.ficha') || /undefined|NaN|null|\[object/.test(tela.textContent)) ruins.push(id + ': ' + tela.textContent.slice(0, 80)); else abertos++;
      }
      return {abertos, ruins};
    }, nomes.map(e => [e.id, e.name.en]));
    console.log('itens abertos:', falhas.abertos, 'de', nomes.length, '| problemas:', falhas.ruins.length, falhas.ruins.slice(0, 5));
    assert.equal(falhas.ruins.length, 0);

    await w.click('#abas button:nth-child(1)');
    assert.ok(await w.locator('#busca').isVisible(), 'a aba Bosses volta');
    assert.deepEqual(erros, []);
    console.log('ok');
  } finally { await c.close(); }
})().catch(e => { console.error('FALHOU:', e.message); process.exit(1); });
