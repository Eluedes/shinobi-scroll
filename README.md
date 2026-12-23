# Shinobi Scroll

Programa de Windows feito por fãs. Mostra um timer de bosses e uma busca de itens em uma janela transparente por cima do Nin Online. Projeto independente, de fã para fã, sem vínculo com o Nin Online nem com o NinScroll.

Os dados são do [NinScroll](https://ninscroll.app), feito por [Maiq](https://maiq.dev).

## Como usar

1. Abra `ShinobiScroll.exe`. Não tem instalação, e funciona no Windows 10 e 11. Ele espera o Nin Online abrir e só então mostra a janela. Se o jogo fechar, volta a esperar.
2. Use o jogo em janela ou em tela cheia sem borda.
3. Na aba **Bosses**, digite o nome para adicionar. Quando o boss morrer, clique em **Matei** ou aperte o atalho (**Ctrl+Shift+1** de fábrica, dá para trocar nas Configurações) para marcar o boss escolhido.
4. Na aba **Monstros**, digite o nome de um monstro ou boss para ver o que ele dropa, a chance e o mapa.
5. Na aba **Itens**, digite o nome em português, inglês ou espanhol para ver drop, chance, mapa, craft e lojas.
6. A barra **Fundo** muda a transparência. O botão **–** deixa só os tempos na tela.

O botão **NinScroll** abre o site no navegador. O botão de **engrenagem** abre as **Configurações**, onde você escolhe o som do aviso (gongo, tambor, sino, flauta ou bipe) e o volume, liga ou desliga o **aviso por voz** (uma voz avisa 20s e 10s antes do nascimento), troca o **idioma** (português, inglês ou espanhol) e muda o **atalho** de marcar — pode ser até uma tecla só. Na primeira vez, o programa usa o idioma do Windows.

## De onde vêm os dados

O programa baixa o catálogo do NinScroll toda vez que abre e confere se há novidades a cada 15 minutos. Quando o jogo muda, basta o NinScroll ser atualizado: não precisa de um .exe novo. Um .exe novo só é necessário se o NinScroll mudar o formato dos dados.

A lista de bosses fica só neste computador. Ela não usa os grupos do NinScroll.

## O que ele faz e o que não faz

- Nada começa sozinho. O tempo só conta quando você clica em Matei ou usa o atalho.
- Para saber se o jogo está aberto, olha os títulos das janelas abertas e procura "Nin Online". É só isso que ele sabe do jogo.
- Não lê a tela, não abre o processo do jogo, não lê a memória dele e não envia teclas nem cliques. Todas as chamadas ao Windows estão em [`Native.cs`](src/ShinobiScroll/Native.cs).
- Só acessa `ninscroll.app`, para baixar o catálogo e as imagens. Nada é enviado. O código está em [`Site.cs`](src/ShinobiScroll/Site.cs).
- Guarda a lista e as opções em `%AppData%\ShinobiScroll` e uma cópia dos dados em `%LocalAppData%\ShinobiScroll`.

As [regras](https://www.ninonline.com/forum/rules/) e os [termos](http://www.ninonline.com/tos.php) do Nin Online não falam de timers externos. Só a equipe do jogo pode confirmar que é permitido.

## Onde ficam os dados

O programa guarda o que baixa do NinScroll (catálogo, imagens) em `%LocalAppData%\ShinobiScroll`, **cifrado** com a proteção do Windows (DPAPI), preso à conta do usuário: os arquivos não são imagens nem texto aberto, e uma cópia levada para outra conta ou outro computador não abre. Suas preferências e os timers ficam em `%AppData%\ShinobiScroll`. Nada é enviado para fora.

Isso dificulta a cópia casual, mas não é segurança absoluta: quem roda o programa na própria conta tem os dados na memória. As imagens, aliás, são do Nin Online e já estão públicas no NinScroll; aqui elas só ficam em cache.

## Créditos

Criador: Eluedes. Fontes: NinScroll.

A moldura, os botões e os ícones são desenhados no próprio código, no estilo das janelas do jogo. Nenhuma imagem extraída do jogo entra no programa. As imagens de bosses e itens vêm do NinScroll.

## Compilar

`dotnet publish src/ShinobiScroll/ShinobiScroll.csproj -c Release -o publish`

## Versões

Cada envio para um Pull Request gera, no **Release** do repositório, uma prévia do `.exe` zipado (marcada como *pre-release*). As versões finais saem quando é criada uma tag `v*`.

## Licença e créditos

O código é de Eluedes, sob a licença **Creative Commons Atribuição-NãoComercial-CompartilhaIgual 4.0 (CC BY-NC-SA 4.0)** (ver [LICENSE](LICENSE)): livre para uso não comercial, mantendo os créditos; e quem alterar o código e distribuir tem que distribuir sob a mesma licença, mantendo-o aberto e não comercial. Não é uso comercial nem fechado.

O programa é oferecido "como está", sem garantias. Se alguém modificar ou usar este código para burlar as regras, os Termos de Uso ou a licença do Nin Online, a responsabilidade é dessa pessoa; Eluedes não se responsabiliza por isso e não tem vínculo com quem o faça.

Os dados, nomes e imagens de bosses, monstros e itens são do Nin Online e do [NinScroll](https://ninscroll.app). O Shinobi Scroll não tem vínculo com eles; é um projeto de fã para fã.
