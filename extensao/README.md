# Boss Timer flutuante para NinScroll

Extensão para Chrome e Edge no computador. Mostra o [Boss Timer do NinScroll](https://ninscroll.app/bosses), feito por [Maiq](https://maiq.dev), em uma janelinha por cima do jogo. Quando o boss morre, você clica em **Matei** e ela conta até ele renascer.

## Como usar

1. Clique no ícone da extensão para abrir a página Bosses do NinScroll.
2. Clique em **Abrir por cima do jogo** e minimize o navegador. Não feche a aba, porque a janelinha fecha junto.
3. Na janelinha, digite o nome do boss para adicionar e clique em **Matei** quando ele morrer.
4. O atalho **Ctrl+Shift+1** marca de novo o último boss sem sair do jogo. Dá para trocar o atalho em `chrome://extensions/shortcuts`.

Use o jogo em janela ou em tela cheia sem borda. Se você estiver em um grupo do NinScroll, a janelinha mostra a lista do grupo.

## Buscar itens

A aba **Itens** tem uma busca própria, em português ou inglês. Ela mostra quem dropa, a chance, o mapa, a receita de craft, onde coletar e onde comprar. Clique em um ingrediente para ver de onde ele vem.

Os dados são do catálogo do NinScroll, lidos na hora. Quando o site não informa o mapa ou a origem, a ficha avisa.

## O que ela faz e o que não faz

- Só funciona no `ninscroll.app`. Lê os cartões da página e o catálogo público do site, e aperta os botões da página por você.
- Não lê a tela, não captura imagem e não sabe se o jogo está aberto.
- Não envia teclas nem cliques para o jogo.
- Não fala com nenhum servidor além do que o próprio NinScroll já usa.

As [regras](https://www.ninonline.com/forum/rules/) e os [termos](http://www.ninonline.com/tos.php) do Nin Online não falam de timers externos. Só a equipe do jogo pode confirmar que é permitido.

## Limites

- O navegador não permite uma janela transparente. Ela é pequena e pode ser arrastada e redimensionada.
- Só uma janelinha por vez.

## Instalar para testar

Em `chrome://extensions`, ligue o **Modo do desenvolvedor**, clique em **Carregar sem compactação** e escolha esta pasta.
