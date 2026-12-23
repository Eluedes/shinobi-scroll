// Busca de itens: de quem cai, com que chance, em que mapa, como fabricar e onde comprar.
// Os dados vêm do catálogo que o próprio ninscroll.app publica, lido quando a aba Itens é aberta.
globalThis.ItensNinScroll = (() => {
  const EVENTOS = {eventHalloween: 'Halloween', eventSnowfall: 'Natal, Snowfall Village', eventChristmas: 'Natal', eventWinter: 'Inverno', eventZodiac: 'Zodíaco', eventWar: 'Guerra', eventLevelUp: 'Level Up'};
  const OFICIOS = {weaving: 'Tecelagem', carpentry: 'Carpintaria', cooking: 'Culinária', forging: 'Forja', transmutation: 'Transmutação', fuinjutsu: 'Fūinjutsu', engineering: 'Engenharia'};
  const RARIDADES = {common: 'Comum', uncommon: 'Incomum', rare: 'Raro', unique: 'Único', enchanted: 'Encantado', legendary: 'Lendário', premium: 'Premium', organization: 'Organização', events: 'Evento'};
  const limpo = s => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();
  const nome = r => r.name.pt || r.name.en;
  let carga = null;   // promessa do catálogo; volta a null se falhar, para tentar de novo

  function carregar() {
    return carga ??= (async () => {
      const pegar = async caminho => { const r = await fetch(caminho); if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); };
      const [catalogo, imagens] = await Promise.all([pegar('/dados/catalogo.json'), pegar('/dados/imagens.json').catch(() => ({}))]);
      const indice = new Map(catalogo.entries.map(e => [e.category + '/' + e.id, e]));
      const itens = catalogo.entries.filter(e => e.category === 'items').map(e => ({
        registro: e, titulo: limpo(nome(e)), chaves: [...new Set([nome(e), e.name.en, ...(e.aliases ?? [])].map(limpo))],
      }));
      return {indice, itens, imagens};
    })().catch(e => { carga = null; throw e; });
  }

  // 0 = nome igual, 1 = começa com o texto, 2 = uma palavra começa com ele, 3 = contém todas as palavras
  function nota(item, q, palavras) {
    let melhor = 9;
    for (const c of item.chaves) melhor = Math.min(melhor, c === q ? 0 : c.startsWith(q) ? 1 : (' ' + c).includes(' ' + q) ? 2 : palavras.every(p => c.includes(p)) ? 3 : 9);
    return melhor;
  }
  function pesquisar({itens}, texto, limite = 30) {
    const q = limpo(texto);
    if (q.length < 2) return [];
    const palavras = q.split(' ');
    return itens.map(i => [nota(i, q, palavras), i]).filter(([n]) => n < 9)
      .sort(([a, x], [b, y]) => a - b || x.titulo.length - y.titulo.length || x.titulo.localeCompare(y.titulo)).slice(0, limite).map(([, i]) => i.registro);
  }

  // ---------- o que se sabe de um item ----------
  function origem({indice}, item) {
    const ligados = (r, rotulo, categoria) => (r?.links ?? []).filter(l => l.label === rotulo && (!categoria || l.category === categoria))
      .map(l => ({ligacao: l, alvo: indice.get(l.category + '/' + l.id)})).filter(x => x.alvo);
    const mapasDe = lista => [...new Set(lista.map(x => nome(x.alvo)))];
    const mapas = r => mapasDe(ligados(r, 'locatedIn', 'places'));
    const criatura = ({ligacao, alvo}) => ({
      nome: nome(alvo), en: alvo.name.en, boss: alvo.group === 'bosses', chance: ligacao.chance ?? null, abaixo: ligacao.rate === 'Below 1%', quantidade: ligacao.amount ?? 1, mapas: mapas(alvo), arco: !!alvo.storyArcs?.length,
    });
    const loja = ({alvo}) => {
      const vendedores = ligados(alvo, 'merchant').map(x => x.alvo);
      return {nome: nome(alvo), mapas: [...new Set([alvo, ...vendedores].flatMap(mapas))]};
    };
    const receita = item.recipes?.[0];
    return {
      drops: ligados(item, 'droppedBy').map(criatura).sort((a, b) => (b.chance ?? -1) - (a.chance ?? -1)),
      domados: ligados(item, 'tamedFrom').map(criatura),
      craft: receita && {
        oficio: OFICIOS[receita.skill] ?? receita.skill, nivel: receita.level, nivelPersonagem: receita.characterLevel ?? null, sucesso: receita.successRate ?? null,
        bancada: !!receita.workbench, desbloquear: !!receita.unlock, rende: [receita.yield ?? 1, receita.yieldMax ?? receita.yield ?? 1],
        ingredientes: receita.ingredients.map(g => ({registro: indice.get('items/' + g.id), id: g.id, quantidade: g.qty})),
      },
      lojas: [...ligados(item, 'soldAt'), ...ligados(item, 'soldBy')].map(loja).filter((l, i, t) => t.findIndex(o => o.nome === l.nome) === i),
      coleta: mapasDe(ligados(item, 'locatedIn', 'places').filter(x => x.ligacao.source === 'client-resource')),
      lugares: mapasDe(ligados(item, 'locatedIn', 'places').filter(x => x.ligacao.source !== 'client-resource')),
      trocas: (item.snowfallTrades ?? []).map(t => t.costs.map(c => c.quantity.toLocaleString('pt-BR') + '× ' + (indice.has('items/' + c.id) ? nome(indice.get('items/' + c.id)) : c.id)).join(' + ')),
      outros: [
        item.activity?.startsWith('fishing') && item.group === 'fishGroup' && 'Pesca. O NinScroll não informa o mapa.',
        item.origins?.cash && 'Loja de NC',
        item.origins?.coupon && 'Loja de Cupom de Evento',
        ...(item.origins?.event ?? []).map(e => 'Evento: ' + (EVENTOS[e] ?? e)),
      ].filter(Boolean),
    };
  }

  // ---------- tela ----------
  const ESTILO = `
    #itens{flex:1;min-height:0;display:flex;flex-direction:column}#itens[hidden]{display:none}
    #item-busca{font:inherit;color:inherit;background:#1a1a1c;border:0;border-bottom:1px solid #3a3a3f;padding:8px;width:100%}#item-busca:focus{outline:2px solid #e2553d;outline-offset:-2px}
    #item-tela{flex:1;overflow-y:auto}
    .item{all:unset;box-sizing:border-box;display:grid;grid-template-columns:32px minmax(0,1fr) auto;gap:8px;align-items:center;width:100%;padding:5px 8px;cursor:pointer;border-bottom:1px solid #2a2a2e}
    .item:hover,.item:focus-visible{background:#2b1c18}.item img,.item .vazio{width:32px;height:32px;object-fit:contain;background:#1f1f22;border-radius:5px}
    small{color:#b3aea3;font-size:12px;display:block}.item b{font-weight:600}
    .voltar{all:unset;cursor:pointer;padding:7px 8px;color:#ff9d86;font-size:13px}.voltar:hover,.voltar:focus-visible{text-decoration:underline}
    .ficha{display:grid;grid-template-columns:40px minmax(0,1fr);gap:8px;align-items:center;padding:0 8px 8px}
    h2{font-size:13px;margin:0;padding:6px 8px;background:#1f1f22;color:#ff9d86}
    .fonte{padding:6px 8px;border-bottom:1px solid #2a2a2e}.fonte .topo{display:flex;justify-content:space-between;gap:8px;font-weight:600}.chance{white-space:nowrap;color:#9fd8b0}`;

  function montar(janela, area) {
    const d = janela.document;
    const el = (tag, classe, texto) => { const e = d.createElement(tag); if (classe) e.className = classe; if (texto != null) e.textContent = texto; return e; };
    const busca = el('input'), tela = el('div');
    busca.id = 'item-busca';
    busca.type = 'search';
    busca.placeholder = 'Buscar item';
    busca.setAttribute('aria-label', 'Buscar item');
    tela.id = 'item-tela';
    area.append(busca, tela);
    let dados = null, caminho = [];   // itens abertos, para o Voltar

    const foto = r => {
      const arquivo = dados.imagens['items/' + r.id];
      if (!arquivo) return el('div', 'vazio');
      const img = el('img');
      img.src = new URL('/' + arquivo, location.origin).href;
      img.alt = '';
      return img;
    };
    const ingles = r => r.name.en !== nome(r) ? r.name.en : '';
    const linha = (r, direita) => {
      const b = el('button', 'item'), meio = el('span');
      b.type = 'button';
      b.dataset.item = r.id;
      const detalhe = [ingles(r), RARIDADES[r.rarity]].filter(Boolean).join(' · ');
      meio.append(el('b', '', nome(r)));
      if (detalhe) meio.append(el('small', '', detalhe));
      b.append(foto(r), meio, el('span', '', direita ?? ''));
      b.addEventListener('click', () => { caminho.push(r); abrirItem(r); });
      return b;
    };
    const local = (mapas, faltou = 'Mapa não informado no NinScroll') => el('small', 'mapas', mapas.length ? 'Mapa: ' + mapas.join(', ') : faltou);
    const fonte = (titulo, direita, ...resto) => {
      const f = el('div', 'fonte'), topo = el('div', 'topo');
      topo.append(el('span', '', titulo), el('span', 'chance', direita));
      f.append(topo, ...resto);
      return f;
    };
    const secao = (titulo, linhas) => linhas.length ? [el('h2', '', titulo), ...linhas] : [];
    const bicho = c => fonte(c.nome + (c.boss ? ' (boss)' : ''), [c.quantidade > 1 && c.quantidade + '×', c.chance !== null && c.chance.toLocaleString('pt-BR', {maximumFractionDigits: 3}) + '%', c.abaixo && 'menos de 1%'].filter(Boolean).join(' · '),
      ...(c.en !== c.nome ? [el('small', '', c.en)] : []), local(c.mapas, c.arco ? 'Aparece em arco de história. Mapa não informado no NinScroll' : undefined));

    function abrirItem(r) {
      const o = origem(dados, r), voltar = el('button', 'voltar', '← Voltar'), ficha = el('div', 'ficha'), texto = el('div'), c = o.craft;
      voltar.type = 'button';
      voltar.addEventListener('click', () => { caminho.pop(); caminho.length ? abrirItem(caminho.at(-1)) : listar(); });
      const nivel = r.itemDetails?.level ?? r.stats?.level;
      texto.append(el('b', '', nome(r)), el('small', '', [ingles(r), RARIDADES[r.rarity], nivel && 'Nível ' + nivel].filter(Boolean).join(' · ')));
      ficha.append(foto(r), texto);
      const partes = [
        ...secao('Quem dropa', o.drops.map(bicho)),
        ...(c ? secao('Craft', [
          fonte(c.oficio + ' nível ' + c.nivel, c.sucesso !== null ? c.sucesso.toLocaleString('pt-BR') + '% de sucesso' : '', el('small', '', [
            c.nivelPersonagem && 'Personagem nível ' + c.nivelPersonagem, c.bancada && 'Precisa de bancada', c.desbloquear && 'Precisa desbloquear a receita',
            c.rende[1] > 1 && 'Rende ' + (c.rende[0] === c.rende[1] ? c.rende[0] : c.rende.join(' a ')),
          ].filter(Boolean).join(' · '))),
          ...c.ingredientes.map(g => g.registro ? linha(g.registro, g.quantidade.toLocaleString('pt-BR') + '×') : fonte(g.id, g.quantidade + '×')),
        ]) : []),
        ...secao('Coleta', o.coleta.length ? [fonte('Encontrado no mapa', '', local(o.coleta))] : []),
        ...secao('Onde conseguir', o.lugares.length ? [fonte('Disponível no mapa', '', local(o.lugares))] : []),
        ...secao('Domar', o.domados.map(bicho)),
        ...secao('À venda', o.lojas.map(l => fonte(l.nome, '', local(l.mapas)))),
        ...secao('Troca no Snowfall', o.trocas.map(t => fonte(t, ''))),
        ...secao('Outras origens', o.outros.map(t => fonte(t, ''))),
      ];
      tela.replaceChildren(voltar, ficha, ...(partes.length ? partes : [el('p', '', 'O NinScroll ainda não informa de onde vem este item.')]));
      tela.scrollTop = 0;
    }

    function listar() {
      caminho = [];
      const achados = pesquisar(dados, busca.value);
      const aviso = limpo(busca.value).length < 2 ? 'Digite o nome do item, em português ou inglês.' : 'Nenhum item com esse nome.';
      tela.replaceChildren(...(achados.length ? achados.map(r => linha(r)) : [el('p', '', aviso)]));
      tela.scrollTop = 0;
    }

    async function preparar() {
      if (dados) return;
      tela.replaceChildren(el('p', '', 'Carregando os itens do NinScroll…'));
      try { dados = await carregar(); listar(); } catch (e) {
        const p = el('p', '', 'Não consegui carregar os itens (' + e.message + '). '), b = el('button', 'voltar', 'Tentar de novo');
        b.addEventListener('click', preparar);
        p.append(b);
        tela.replaceChildren(p);
      }
    }
    busca.addEventListener('input', () => { if (dados) listar(); });
    busca.addEventListener('keydown', e => { if (e.key === 'Enter' && !caminho.length) tela.querySelector('.item')?.click(); });
    return {abrir() { busca.focus(); preparar(); }};
  }

  return {ESTILO, montar};
})();
