# Nin Auxiliar

Programa de Windows feito por fãs. Mostra um timer de bosses e uma busca de itens em uma janela transparente por cima do Nin Online. Ferramenta não oficial, sem ligação com a equipe do jogo.

Os dados são do [NinScroll](https://ninscroll.app), feito por [Maiq](https://maiq.dev).

## Como usar

1. Abra `NinAuxiliar.exe`. Não tem instalação, e funciona no Windows 10 e 11.
2. Use o jogo em janela ou em tela cheia sem borda.
3. Na aba **Bosses**, digite o nome para adicionar. Quando o boss morrer, clique em **Matei** ou aperte **Ctrl+Shift+1** para marcar o último boss.
4. Na aba **Itens**, digite o nome em português ou inglês para ver drop, chance, mapa, craft e lojas.
5. A barra **Fundo** muda a transparência. O botão **–** deixa só os tempos na tela.

A lista de bosses fica só neste computador. Ela não usa os grupos do NinScroll.

## O que ele faz e o que não faz

- Nada começa sozinho. O tempo só conta quando você clica em Matei ou usa o atalho.
- Não lê a tela, não procura o jogo, não acessa outros programas e não envia teclas nem cliques. Todas as chamadas ao Windows estão em [`Native.cs`](Native.cs).
- Só acessa `ninscroll.app`, para baixar o catálogo e as imagens. Nada é enviado. O código está em [`Site.cs`](Site.cs).
- Guarda a lista e as opções em `%AppData%\NinAuxiliar` e uma cópia dos dados em `%LocalAppData%\NinAuxiliar`.

As [regras](https://www.ninonline.com/forum/rules/) e os [termos](http://www.ninonline.com/tos.php) do Nin Online não falam de timers externos. Só a equipe do jogo pode confirmar que é permitido.

## Compilar

`dotnet publish src/Auxiliar/Auxiliar.csproj -c Release -o publish-auxiliar`
