// Espelha os cartões do Boss Timer do NinScroll em uma janela flutuante do navegador.
// Os dados, os tempos e os grupos continuam sendo do site: "Matei" aperta o botão "Morreu agora" do cartão.
// Nada aqui captura a tela, lê o jogo, envia teclas ou fala com outro servidor.
(() => {
  const ler = (chave, padrao) => { try { return JSON.parse(localStorage.getItem(chave)) ?? padrao; } catch { return padrao; } };
  const gravar = (chave, valor) => { try { localStorage.setItem(chave, JSON.stringify(valor)); } catch { /* sem armazenamento */ } };
  const naPagina = () => /^\/bosses(\/|$)/.test(location.pathname);
  const cartao = id => [...document.querySelectorAll('.bt-card')].find(c => c.dataset.boss === id);

  let janela = null;
  let escolhido = ler('bt-janelinha-escolhido', '');
  let som = ler('bt-janelinha-som', true);
  let audio = null;
  const nasce = new Map();   // id -> {texto, quando}
  const tocados = new Set();

  // ---------- leitura dos cartões do site ----------
  const segundos = texto => /^\d+(:\d{2}){1,2}$/.test(texto) ? texto.split(':').reduce((t, n) => t * 60 + Number(n), 0) : null;

  // O navegador desacelera a aba quando ela fica atrás do jogo, e o relógio do site pode parar por até 1 minuto.
  // Por isso guardamos a hora do nascimento no instante em que o site muda o texto, e contamos daqui.
  function anotar() {
    for (const c of document.querySelectorAll('.bt-card')) {
      const id = c.dataset.boss, texto = c.querySelector('[data-relogio] strong')?.textContent.trim() ?? '';
      const estado = c.dataset.estado;
      if (estado === 'esperando') { nasce.delete(id); continue; }
      if (estado === 'nasceu') { if (!nasce.has(id)) { nasce.set(id, {texto, quando: 0}); } continue; }
      const s = segundos(texto), antes = nasce.get(id);
      if (s === null || antes?.texto === texto) continue;
      const quando = Date.now() + s * 1000;
      // O texto é arredondado em segundos: só troca quando a diferença é real, para o relógio não tremer.
      nasce.set(id, {texto, quando: antes && Math.abs(antes.quando - quando) < 1500 ? antes.quando : quando});
    }
  }

  function bosses() {
    return [...document.querySelectorAll('.bt-card')].map(c => {
      const id = c.dataset.boss;
      return {id, nome: c.querySelector('.bt-nome')?.textContent ?? id, imagem: c.querySelector('.bt-retrato img')?.src ?? '', quando: nasce.get(id)?.quando ?? null};
    }).sort((a, b) => ordem(a) - ordem(b));
  }
  const ordem = b => b.quando === null ? 2e15 : b.quando > Date.now() ? b.quando : 1e15;

  function matei(id) {
    const botao = cartao(id)?.querySelector('[data-acao="morreu"]');
    if (!botao) return;
    nasce.delete(id);
    botao.click();
    anotar();
    desenhar();
  }

  // ---------- adicionar boss: usa a busca do próprio site ----------
  function buscar(texto) {
    const campo = document.querySelector('.bt-busca'), achados = janela?.document.getElementById('achados');
    if (!achados) return;
    if (campo) { campo.value = texto; campo.dispatchEvent(new Event('input', {bubbles: true})); }
    achados.replaceChildren(...[...document.querySelectorAll('.bt-sugestao')].slice(0, 5).map(s => {
      const b = janela.document.createElement('button'), id = s.dataset.adicionar;
      b.type = 'button';
      b.textContent = s.querySelector('span')?.firstChild?.textContent ?? id;
      b.addEventListener('click', () => {
        document.querySelector(`.bt-sugestao[data-adicionar="${CSS.escape(id)}"]`)?.click();
        janela.document.getElementById('busca').value = '';
        achados.replaceChildren();
        if (!cartao(escolhido)) escolher(id);
        desenhar();
      });
      return b;
    }));
  }
  function escolher(id) { escolhido = id; gravar('bt-janelinha-escolhido', id); }

  // ---------- som ----------
  function tocar() {
    if (!som || !audio) return;
    [880, 1175, 880].forEach((freq, i) => {
      const t = audio.currentTime + i * .22, o = audio.createOscillator(), v = audio.createGain();
      o.frequency.value = freq;
      v.gain.setValueAtTime(.12, t);
      v.gain.exponentialRampToValueAtTime(.0001, t + .2);
      o.connect(v).connect(audio.destination);
      o.start(t);
      o.stop(t + .21);
    });
  }
  function conferirSom() {
    for (const [id, {quando}] of nasce) {
      const atraso = Date.now() - quando, chave = id + quando;
      if (quando && atraso >= 0 && atraso < 5000 && !tocados.has(chave)) { tocados.add(chave); tocar(); }
    }
  }

  // ---------- janela ----------
  const ESTILO = `
    *{box-sizing:border-box}html,body{height:100%}html{color-scheme:dark}
    body{margin:0;background:#0f0f10;color:#f3efe6;font:14px/1.3 system-ui,"Segoe UI",sans-serif;display:flex;flex-direction:column}
    #abas{display:flex;background:#1a1a1c}#abas button{all:unset;flex:1;text-align:center;padding:7px;cursor:pointer;color:#b3aea3;border-bottom:2px solid transparent}
    #abas button[aria-selected=true]{color:#fff;font-weight:600;border-color:#e2553d}#abas button:focus-visible{outline:2px solid #f3efe6;outline-offset:-2px}
    #bosses{flex:1;min-height:0;display:flex;flex-direction:column}#bosses[hidden]{display:none}
    #lista{flex:1;overflow-y:auto}
    .b{display:grid;grid-template-columns:40px minmax(0,1fr) auto auto;gap:8px;align-items:center;padding:6px 8px;border-bottom:1px solid #2a2a2e}
    .b.sel{background:#2b1c18}
    img,.sem{width:40px;height:40px;object-fit:contain;background:#1f1f22;border-radius:6px;display:grid;place-items:center;font-weight:700}
    .nome{all:unset;cursor:pointer;display:block;max-width:100%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-weight:600}
    .nome:focus-visible,button:focus-visible{outline:2px solid #f3efe6}
    .t{font-size:20px;font-weight:700;font-variant-numeric:tabular-nums;line-height:1.1}
    .t.pouco{color:#ff9d86}.t.nasceu{color:#9fd8b0}.t.espera{font-size:13px;font-weight:400;color:#b3aea3}
    .matei{font:inherit;font-weight:650;color:#160603;background:#e2553d;border:0;border-radius:6px;min-height:36px;padding:0 12px;cursor:pointer}
    .tirar{all:unset;cursor:pointer;color:#b3aea3;font-size:18px;width:24px;height:36px;text-align:center}.tirar:hover{color:#fff}
    #busca{font:inherit;color:inherit;background:#1a1a1c;border:0;border-bottom:1px solid #3a3a3f;padding:8px;width:100%}#busca:focus{outline:2px solid #e2553d;outline-offset:-2px}
    #achados button{all:unset;display:block;box-sizing:border-box;width:100%;padding:8px;cursor:pointer;background:#232326;border-bottom:1px solid #3a3a3f}#achados button:hover,#achados button:focus-visible{background:#4a2a22}
    footer{display:flex;justify-content:space-between;gap:8px;padding:5px 8px;font-size:12px;color:#b3aea3;background:#1a1a1c}
    footer[hidden]{display:none}label{display:flex;gap:5px;align-items:center;white-space:nowrap}p{padding:12px;margin:0;color:#b3aea3}`;

  async function abrir() {
    try { audio ??= new AudioContext(); audio.resume(); } catch { /* sem áudio */ }
    if (janela) { janela.focus(); return; }
    janela = await documentPictureInPicture.requestWindow({width: 320, height: 300});
    const d = janela.document;
    const estilo = d.createElement('style');
    estilo.textContent = ESTILO + ItensNinScroll.ESTILO;
    d.head.append(estilo);
    d.title = 'NinScroll';
    const lista = d.createElement('div'), rodape = d.createElement('footer'), dica = d.createElement('span'), rotulo = d.createElement('label'), caixa = d.createElement('input');
    lista.id = 'lista';
    dica.id = 'dica';
    caixa.type = 'checkbox';
    caixa.checked = som;
    caixa.addEventListener('change', () => { som = caixa.checked; gravar('bt-janelinha-som', som); });
    rotulo.append(caixa, 'Som');
    rodape.append(dica, rotulo);
    const busca = d.createElement('input'), achados = d.createElement('div');
    busca.id = 'busca';
    busca.type = 'search';
    busca.placeholder = 'Adicionar boss';
    busca.setAttribute('aria-label', 'Adicionar boss');
    busca.addEventListener('input', () => buscar(busca.value));
    busca.addEventListener('keydown', e => { if (e.key === 'Enter') achados.querySelector('button')?.click(); });
    achados.id = 'achados';
    const areaBosses = d.createElement('div'), areaItens = d.createElement('div'), abas = d.createElement('div');
    areaBosses.id = 'bosses';
    areaItens.id = 'itens';
    areaItens.hidden = true;
    abas.id = 'abas';
    abas.setAttribute('role', 'tablist');
    const itens = ItensNinScroll.montar(janela, areaItens);
    for (const [texto, area] of [['Bosses', areaBosses], ['Itens', areaItens]]) {
      const aba = d.createElement('button');
      aba.type = 'button';
      aba.textContent = texto;
      aba.setAttribute('role', 'tab');
      aba.setAttribute('aria-selected', String(area === areaBosses));
      aba.addEventListener('click', () => {
        for (const outra of abas.children) outra.setAttribute('aria-selected', String(outra === aba));
        areaBosses.hidden = area !== areaBosses;
        areaItens.hidden = area !== areaItens;
        rodape.hidden = area === areaItens; // o rodapé é do timer; a ficha do item usa o espaço
        if (area === areaItens) itens.abrir();
      });
      abas.append(aba);
    }
    areaBosses.append(busca, achados, lista);
    d.body.append(abas, areaBosses, areaItens, rodape);
    lista.addEventListener('click', e => {
      const linha = e.target.closest('.b');
      if (!linha) return;
      const id = linha.dataset.id;
      if (e.target.closest('.matei')) { escolher(id); matei(id); } // o atalho passa a valer para o último boss marcado
      else if (e.target.closest('.tirar')) { cartao(id)?.querySelector('[data-acao="remover"]')?.click(); nasce.delete(id); desenhar(); }
      else if (e.target.closest('.nome')) { escolher(id); desenhar(); }
    });
    // O relógio roda na janelinha, que fica visível e por isso não é desacelerada.
    janela.setInterval(() => { anotar(); conferirSom(); desenhar(); }, 250);
    janela.addEventListener('pagehide', () => { janela = null; mostrarBotao(); });
    anotar();
    desenhar();
    mostrarBotao();
  }

  function relogio(quando) {
    if (quando === null) return ['Esperando a morte', 'espera'];
    const s = Math.ceil((quando - Date.now()) / 1000);
    if (s <= 0) return ['Nasceu', 'nasceu'];
    const h = Math.floor(s / 3600), m = Math.floor(s % 3600 / 60), r = String(s % 60).padStart(2, '0');
    return [(h ? h + ':' + String(m).padStart(2, '0') : m) + ':' + r, s <= 60 ? 'pouco' : ''];
  }

  function linhaNova(d, b) {
    const linha = d.createElement('div'), meio = d.createElement('div'), nome = d.createElement('button'), t = d.createElement('div'), ok = d.createElement('button');
    linha.dataset.id = b.id;
    let foto = d.createElement('div');
    if (b.imagem) { foto = d.createElement('img'); foto.src = b.imagem; foto.alt = ''; } else { foto.className = 'sem'; foto.textContent = b.nome.slice(0, 1); }
    nome.className = 'nome';
    nome.title = 'Usar este boss no atalho Ctrl+Shift+1';
    ok.className = 'matei';
    ok.textContent = 'Matei';
    const tirar = d.createElement('button');
    tirar.className = 'tirar';
    tirar.textContent = '×';
    tirar.title = 'Tirar da lista';
    tirar.setAttribute('aria-label', 'Tirar da lista');
    meio.append(nome, t);
    linha.append(foto, meio, ok, tirar);
    return linha;
  }

  function desenhar() {
    if (!janela) return;
    const d = janela.document, lista = d.getElementById('lista'), itens = bosses();
    if (!itens.length) {
      const aviso = naPagina() ? 'Digite acima o nome de um boss para adicionar.' : 'Volte para a página Bosses do NinScroll.';
      if (lista.textContent !== aviso) { const p = d.createElement('p'); p.textContent = aviso; lista.replaceChildren(p); }
    } else {
      // Reaproveita as linhas: recriar tudo a cada passo faria um clique se perder.
      lista.querySelector('p')?.remove();
      const velhas = new Map([...lista.children].map(l => [l.dataset.id, l]));
      itens.forEach((b, i) => {
        const linha = velhas.get(b.id) ?? linhaNova(d, b);
        velhas.delete(b.id);
        const [texto, classe] = relogio(b.quando), nome = linha.querySelector('.nome'), t = nome.nextElementSibling;
        if (nome.textContent !== b.nome) nome.textContent = b.nome;
        if (t.textContent !== texto) t.textContent = texto;
        t.className = 't ' + classe;
        linha.className = b.id === escolhido ? 'b sel' : 'b';
        if (lista.children[i] !== linha) lista.insertBefore(linha, lista.children[i] ?? null);
      });
      for (const l of velhas.values()) l.remove();
    }
    const dica = itens.some(b => b.id === escolhido) ? 'Atalho marca: ' + itens.find(b => b.id === escolhido).nome : 'Clique em um nome para usar o atalho';
    if (d.getElementById('dica').textContent !== dica) d.getElementById('dica').textContent = dica;
  }

  // ---------- botão na página ----------
  const botao = document.createElement('button');
  botao.id = 'bt-janelinha';
  botao.type = 'button';
  botao.textContent = 'Abrir por cima do jogo';
  botao.style.cssText = 'position:fixed;right:20px;bottom:20px;z-index:99999;font:600 16px system-ui,sans-serif;color:#160603;background:#e2553d;border:0;border-radius:8px;min-height:48px;padding:0 20px;cursor:pointer;box-shadow:0 4px 16px #0008';
  botao.addEventListener('click', () => abrir().catch(e => { botao.textContent = 'O navegador não abriu a janela: ' + e.message; }));
  function mostrarBotao() {
    if (!window.documentPictureInPicture) { botao.disabled = true; botao.textContent = 'Use Chrome ou Edge no computador para abrir por cima do jogo'; }
    botao.hidden = !naPagina() || !!janela;
    botao.style.display = botao.hidden ? 'none' : '';
    if (!botao.isConnected) document.body.append(botao);
  }
  mostrarBotao();
  setInterval(mostrarBotao, 1000);
  new MutationObserver(anotar).observe(document.body, {subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['data-estado']});

  chrome.runtime.onMessage.addListener(m => { if (m === 'matei' && janela && escolhido) matei(escolhido); });
})();
