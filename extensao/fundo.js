// O ícone abre o Boss Timer do site. O atalho avisa a página, que marca o boss escolhido.
const PAGINA = 'https://ninscroll.app/bosses';

chrome.action.onClicked.addListener(async () => {
  const [aba] = await chrome.tabs.query({url: PAGINA + '*'});
  if (!aba) return chrome.tabs.create({url: PAGINA});
  await chrome.tabs.update(aba.id, {active: true});
  await chrome.windows.update(aba.windowId, {focused: true});
});

chrome.commands.onCommand.addListener(async comando => {
  if (comando !== 'matei') return;
  for (const aba of await chrome.tabs.query({url: PAGINA + '*'})) chrome.tabs.sendMessage(aba.id, 'matei').catch(() => {});
});
