# Nin Boss Timer

Há três ferramentas neste repositório:

- **[Extensão de navegador](extensao/README.md):** timer em uma janelinha por cima do jogo. Você clica em Matei, e nada lê a tela.
- **[Shinobi Scroll](src/Auxiliar/README.md):** programa de Windows com o mesmo timer e a busca de itens, em uma janela transparente. Você clica em Matei, e nada lê a tela.
- **Programa de Windows com detecção automática**, descrito abaixo. Está parado até a equipe do Nin Online autorizar a leitura de tela. Não use na sua conta antes disso.

Timer de respawn para bosses do Nin Online, feito por fãs. Quando a barra de HP do boss zera, aparece um pop-up transparente sobre o jogo com a imagem do boss, o nome e quanto falta para ele renascer.

Nomes, locais e tempos dos bosses: [NinScroll](https://ninscroll.app), feito por [Maiq](https://maiq.dev).

Projeto de fã, sem ligação com a equipe do Nin Online.

## Antes de usar

Os [termos do Nin Online](http://www.ninonline.com/tos.php) (seção 5) proíbem usar visão computacional e outras ferramentas para jogar, reagir ou tomar decisões por você, mesmo sem alterar o jogo. Este programa só observa a tela e mostra um relógio, mas os termos não dizem se isso é permitido. **Peça autorização à equipe do jogo pelo fórum oficial antes de usar na sua conta.** O risco de punição é de quem usa.

## O que o programa faz e o que não faz

- Lista os títulos das janelas abertas para achar o jogo.
- Copia da tela só a área que você marcou, e só quando a janela do jogo está na frente. Ao marcar, tira uma foto da janela inteira do jogo, que não é salva.
- Lê o nome do boss com o leitor de texto do próprio Windows, no seu computador.
- Não abre o processo do jogo, não lê a memória dele e não altera arquivos.
- Não envia teclas nem cliques.
- Não acessa a internet.
- Não pede administrador e não instala nada. Usa o .NET Framework 4.8, que já vem no Windows 10 (a partir da versão 1903) e no Windows 11.
- Guarda as configurações e as imagens que você recortar em `%AppData%\NinBossTimer`. Para remover tudo, apague essa pasta e o `.exe`.

- Não tenta se esconder do antihack. O nome da janela, do arquivo e do processo são os do programa.

Isso não garante que um antihack nunca vá estranhar o programa, já que ele fica por cima do jogo e copia pixels da tela. Por isso vale pedir autorização antes.

As chamadas ao Windows estão todas em [`src/App/Native.cs`](src/App/Native.cs), e a leitura de texto em [`src/App/Ocr.cs`](src/App/Ocr.cs).

## Como usar

1. Abra o jogo em janela ou em tela cheia sem borda. Em tela cheia exclusiva, o pop-up pode não aparecer.
2. Abra o `NinBossTimer.exe`. Ele reconhece a janela do Nin Online sozinho, pelo título. Se não reconhecer, use **Escolher a janela à mão**.
3. Com um boss de vida cheia na tela, clique em **Marcar barra de HP** e arraste em volta do nome e da barra. Só precisa fazer uma vez.
4. Jogue. Para posicionar o pop-up, marque **Mover o pop-up**. Não deixe o pop-up em cima da barra de HP.

A lista já vem com os nomes em inglês e português e o tempo de respawn. Você pode corrigir os dados e recortar a imagem do boss direto do jogo. **Abrir simulação** mostra o ciclo completo sem o jogo.

O Windows pode avisar que o programa é de um autor desconhecido, porque o `.exe` não tem assinatura digital paga.

## Limites conhecidos

- Se você se afastar com o boss quase morto (até 25% de vida, ajustável), o programa pode contar como morte. Use **Desfazer último**.
- Os nomes e tempos são uma cópia dos dados do NinScroll e podem mudar com atualizações do jogo. `tools/atualizar-bosses.py` gera a lista de novo.

## Conferir o .exe

Cada versão publicada é compilada pelo GitHub a partir deste código. Para conferir a origem:

```
gh attestation verify NinBossTimer.exe --repo Eluedes/nin-boss-timer
```

## Compilar

Com o [SDK do .NET 10](https://dotnet.microsoft.com/download):

```
dotnet test tests/Tests.csproj
dotnet publish src/App/App.csproj -c Release -o publish
```

Licença MIT.
