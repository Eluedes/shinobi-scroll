# Shinobi Scroll

Timer de bosses e busca de itens para o [Nin Online](https://www.ninonline.com), numa janela transparente por cima do jogo. Projeto independente, de fã para fã, sem vínculo com o Nin Online nem com o NinScroll.

Os dados vêm do [NinScroll](https://ninscroll.app), de [Maiq](https://maiq.dev).

## Recursos

- **Timer de bosses** — marque a morte com um clique ou atalho e acompanhe o renascimento.
- **Avisos** — som e voz gravada (feminina ou masculina) avisam 20 e 10 segundos antes de o boss nascer.
- **Balão na bandeja** — minimize para a bandeja e um balão aparece sobre o jogo quando o boss está perto de nascer.
- **Busca** — monstros e itens com drops, chance, mapa, craft e lojas. O nome do mapa abre o local no NinScroll.
- **Três idiomas** — português, inglês e espanhol.
- **Janela transparente** e ajustável, por cima do jogo em janela ou em tela cheia sem borda.

## Como usar

1. Baixe o `ShinobiScroll.exe` na [última versão](../../releases) e execute. Não precisa instalar e funciona no Windows 10 e 11.
2. Abra o Nin Online: a janela aparece sozinha por cima do jogo.
3. Na aba **Bosses**, adicione um boss e clique em **Matei** (ou use o atalho) quando ele morrer.
4. Nas abas **Monstros** e **Itens**, pesquise para ver drops, mapas, craft e lojas.
5. No botão de **engrenagem**, ajuste som, voz (estilo feminino ou masculino), idioma e atalho.

## Privacidade

O Shinobi Scroll não interfere no jogo:

- Nada começa sozinho: o tempo só conta quando você marca a morte.
- Para saber se o jogo está aberto, apenas verifica os títulos das janelas abertas. Não lê a tela, a memória nem os arquivos do jogo, e não envia teclas nem cliques.
- Só acessa o `ninscroll.app`, para baixar o catálogo e as imagens. Nada é enviado.
- A lista de bosses e as preferências ficam só no seu computador.

As regras e os Termos de Uso do Nin Online não mencionam timers externos; só a equipe do jogo pode confirmar que é permitido.

## Compilar

Requer o [.NET SDK](https://dotnet.microsoft.com/download).

```
dotnet publish src/ShinobiScroll/ShinobiScroll.csproj -c Release -o publish
```

O executável sai em `publish/ShinobiScroll.exe`. Cada Pull Request gera uma prévia no Releases; as versões finais saem nas tags `v*`.

## Créditos

Criado por **Eluedes**. Dados e imagens de bosses, monstros e itens: [NinScroll](https://ninscroll.app). A moldura, os botões e os ícones são desenhados no próprio código, no estilo do jogo — nenhuma imagem extraída do jogo entra no programa.

## Licença

Código sob [CC BY-NC-SA 4.0](LICENSE): uso não comercial, mantendo os créditos; quem alterar e distribuir deve manter a mesma licença.

O programa é oferecido "como está", sem garantias. Se alguém modificar ou usar este código para burlar as regras, os Termos de Uso ou a licença do Nin Online, a responsabilidade é dessa pessoa; Eluedes não se responsabiliza e não tem vínculo com quem o faça.

Os dados, nomes e imagens de bosses, monstros e itens pertencem ao Nin Online e ao [NinScroll](https://ninscroll.app).
