# Abre o Shinobi Scroll no Windows, usa como uma pessoa usaria (mouse e teclado) e salva capturas.
# Uma janela vazia chamada "Nin Online" faz o papel do jogo: ela tem que continuar com o foco depois de um clique em Matei.
# Usa o catalogo real do ninscroll.app. O site as vezes recusa as maquinas do GitHub (HTTP 403); por isso um pedaco do catalogo
# ja fica guardado antes, e nesse caso o teste segue pelo caminho "sem acesso ao site". A linha "dados:" diz qual foi usado. Texto sem acento de proposito: o PowerShell 5 le este arquivo como ANSI.
param([string]$Exe, [string]$Fotos)
$ErrorActionPreference = 'Stop'
[void](New-Item -ItemType Directory -Force $Fotos)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class U {
  [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32")] public static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
  [DllImport("user32")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  delegate bool Cada(IntPtr h, IntPtr p);
  [DllImport("user32")] static extern bool EnumWindows(Cada f, IntPtr p);
  [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
  public static string Janelas() {
    var tudo = new System.Text.StringBuilder();
    EnumWindows((h, _) => { var t = new System.Text.StringBuilder(80); var c = new System.Text.StringBuilder(80); uint p;
      if (IsWindowVisible(h) && GetWindowText(h, t, 80) > 0) { GetClassName(h, c, 80); GetWindowThreadProcessId(h, out p); tudo.Append(p + ":" + t + " [" + c + "] | "); } return true; }, IntPtr.Zero);
    return tudo.ToString();
  }
}
'@
function Frente { $p = [uint32]0; [void][U]::GetWindowThreadProcessId([U]::GetForegroundWindow(), [ref]$p); $p }
function Confere($ok, $texto) { if (-not $ok) { Foto 'falha'; throw "FALHOU: $texto" }; Write-Host "ok: $texto" }
function Foto($nome) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  [System.Drawing.Graphics]::FromImage($i).CopyFromScreen(0, 0, 0, 0, $i.Size)
  $i.Save((Join-Path (Resolve-Path $Fotos) "$nome.png"))
}
function Acha($prop, $valor, $segundos = 15) {
  $c = New-Object System.Windows.Automation.PropertyCondition $prop, $valor
  for ($i = 0; $i -lt $segundos * 4; $i++) {
    $e = $script:janela.FindFirst('Descendants', $c)
    if ($e) { return $e }
    Start-Sleep -Milliseconds 250
  }
  Foto 'falha'
  Write-Host "na tela:" (($script:janela.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.AutomationId + '=' + $_.Current.Name }) -join ' | ')
  throw "FALHOU: nao achei $valor"
}
$PorId = [System.Windows.Automation.AutomationElement]::AutomationIdProperty
function Clica($id) {
  # Espera a posicao parar: trocar de idioma muda o texto e pode mover os botoes.
  $e = Acha $PorId $id; $r = $e.Current.BoundingRectangle
  for ($i = 0; $i -lt 20; $i++) { Start-Sleep -Milliseconds 150; $antes = $r; $r = $e.Current.BoundingRectangle; if ($r -eq $antes) { break } }
  [void][U]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)); Start-Sleep -Milliseconds 150
  [U]::mouse_event(2, 0, 0, 0, 0); [U]::mouse_event(4, 0, 0, 0, 0); Start-Sleep -Milliseconds 500
}
# Rola a aba de configuracao (que pode nao caber numa janela baixa) para o elemento aparecer e poder ser clicado.
function Rolar($id, $pct) {
  $e = Acha $PorId $id
  try { $e.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, $pct); Start-Sleep -Milliseconds 400 } catch { }
}
# A janela visivel do programa que tem o elemento pedido.
function Janela($id) {
  $dono = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $app.Id
  $tem = New-Object System.Windows.Automation.PropertyCondition $PorId, $id
  for ($i = 0; $i -lt 120; $i++) {
    foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $dono)) { if ($w.FindFirst('Descendants', $tem)) { return $w } }
    Start-Sleep -Milliseconds 250
  }
  Foto 'falha'
  Write-Host "programa: pid $($app.Id), fechou: $($app.HasExited), respondendo: $($app.Responding)"
  Write-Host "janelas visiveis: $([U]::Janelas())"
  foreach ($vez in 1..3) {
    $app.Refresh(); Write-Host "cpu usada: $($app.TotalProcessorTime.TotalSeconds) s, fila de janelas: $([U]::Janelas())"
    foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $dono)) { Write-Host "vista pelo teste: '$($w.Current.Name)' $($w.Current.ClassName) $($w.Current.BoundingRectangle):" (($w.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.AutomationId + '=' + $_.Current.Name }) -join ' | ') }
    Start-Sleep 3
  }
  throw "FALHOU: nenhuma janela com $id"
}
function Tempo($boss) { (Acha $PorId "tempo-$boss").Current.Name }

# O programa nao pode conter nenhuma chamada de captura de tela, leitura de processo, envio de teclas ou gancho de teclado.
# (GetForegroundWindow NAO entra aqui: ela so diz qual janela esta em primeiro plano, nao le a tela/memoria nem envia input.
#  O app a usa para esconder o overlay quando o jogo nao esta na frente, como ja usa EnumWindows/GetWindowText para saber se o jogo esta aberto.)
$bytes = [IO.File]::ReadAllBytes((Resolve-Path $Exe))
$texto = [Text.Encoding]::ASCII.GetString($bytes) + [Text.Encoding]::Unicode.GetString($bytes)
foreach ($x in 'BitBlt', 'PrintWindow', 'CopyFromScreen', 'GetPixel', 'OpenProcess', 'ReadProcessMemory', 'WriteProcessMemory', 'SendInput', 'keybd_event', 'mouse_event', 'SetWindowsHook', 'GetAsyncKeyState') {
  Confere (-not $texto.Contains($x)) "o exe nao contem $x"
}

function AbreJogo {
  $codigo = 'Add-Type -AssemblyName System.Windows.Forms; $f = New-Object System.Windows.Forms.Form; $f.Text = "Nin Online"; $f.WindowState = "Maximized"; $f.BackColor = "DarkKhaki"; [void]$f.ShowDialog()'
  Start-Process powershell -PassThru -WindowStyle Minimized -ArgumentList '-NoProfile', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($codigo)))
}
$guardado = Join-Path $env:LOCALAPPDATA 'ShinobiScroll'
[void](New-Item -ItemType Directory -Force $guardado)
Copy-Item (Join-Path $PSScriptRoot 'catalogo-exemplo.json') (Join-Path $guardado 'catalogo.json')
Set-Content (Join-Path $guardado 'imagens.json') '{}' -Encoding ascii
$app = Start-Process (Resolve-Path $Exe) -PassThru
$janela = Janela 'Waiting'
Confere $true 'sem o jogo, mostra a espera'; Foto '0-esperando'
$jogo = AbreJogo
$janela = Janela 'BossSearch'
Confere $true 'com o jogo aberto, a janela aparece'
$foco = Frente
Confere ($foco -ne $app.Id) 'abrir nao rouba o foco'
$t = Get-Date; [void](Acha ([System.Windows.Automation.AutomationElement]::NameProperty) 'Type a boss name above to add it.' 60) # o Windows do GitHub esta em ingles
Write-Host "ok: catalogo pronto em $([int]((Get-Date) - $t).TotalSeconds) s"

Clica 'CreditsButton'; Foto '1-credits-en'
Confere ((Acha $PorId 'Disclaimer').Current.Name -match 'not affiliated') 'creditos em ingles'
Confere ((Acha $PorId 'CreditsAuthor').Current.Name -eq 'Eluedes') 'o criador e so Eluedes'
Confere ((Acha $PorId 'VersionLabel').Current.Name -match 'Shinobi Scroll v1\.') "creditos mostram a versao: $((Acha $PorId 'VersionLabel').Current.Name)"
Confere (-not $janela.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition $PorId, 'BossesTab'))) 'creditos sem as abas'
Clica 'CreditsClose'; [void](Acha $PorId 'BossesTab'); Foto '1-barra'
# Idioma agora fica na aba de configuracao. Comeca em ingles (Windows do GitHub); testa espanhol e deixa em portugues para o resto do teste.
Clica 'ConfigButton'; [void](Acha $PorId 'idioma-pt')
Clica 'idioma-es'; Confere ((Acha $PorId 'ConfigClose').Current.Name -eq 'Volver') 'troca para espanhol'
Clica 'idioma-pt'; Confere ((Acha $PorId 'ConfigClose').Current.Name -eq 'Voltar') 'troca para portugues'; Foto '1-config'
Clica 'ConfigButton'; [void](Acha $PorId 'BossSearch')
Clica 'BossSearch'
Confere ((Frente) -eq $app.Id) 'clicar na pesquisa liga o teclado'
[System.Windows.Forms.SendKeys]::SendWait('gafuki'); Start-Sleep 1; Foto '1-busca'
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
[System.Windows.Forms.SendKeys]::SendWait('kiritomo'); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 1

# Volta para o "jogo" e marca os dois sem tirar o foco dele.
[void][U]::SetCursorPos(200, 400); [U]::mouse_event(2, 0, 0, 0, 0); [U]::mouse_event(4, 0, 0, 0, 0); Start-Sleep 1
Confere ((Frente) -ne $app.Id) 'o jogo voltou a ter o foco'
Clica 'matei-gafuki'; Clica 'matei-kiritomo'
Confere ((Frente) -ne $app.Id) 'clicar em Matei nao tira o foco do jogo'
Confere ((Tempo 'gafuki') -match '^(10:00|9:5\d)$') "Gafuki conta de 10 min: $(Tempo 'gafuki')"
Foto '2-contando'
Start-Sleep 16
Confere ((Tempo 'kiritomo') -eq 'Nasceu') 'Kiritomo nasceu depois de 15 s'
foreach ($k in 0x11, 0x10, 0x31) { [U]::keybd_event($k, 0, 0, 0) }; foreach ($k in 0x31, 0x10, 0x11) { [U]::keybd_event($k, 0, 2, 0) }; Start-Sleep 1
Confere ((Tempo 'kiritomo') -match '^0:1\d$') "Ctrl+Shift+1 marca o ultimo boss: $(Tempo 'kiritomo')"

Clica 'MonstersTab'; Clica 'MonsterSearch'
[System.Windows.Forms.SendKeys]::SendWait('larva'); Start-Sleep 1
Clica 'larva'; [void](Acha $PorId 'cocoon'); Foto '3-monstro'; Clica 'cocoon'; [void](Acha $PorId 'larva')
Confere $true 'monstro mostra o drop, e o drop abre o item'
Clica 'ItemsTab'; Clica 'ItemSearch'
[System.Windows.Forms.SendKeys]::SendWait('blood katana'); Start-Sleep 1
Clica 'blood-katana'; Start-Sleep 2
[void](Acha $PorId 'wooden-katana'); Foto '3-item'
# Aba de configuracao: som, volume, aviso por voz e atalho.
Clica 'ConfigButton'; [void](Acha $PorId 'SoundSwitch'); Rolar 'ConfigPage' 0; Foto '4-config'
Clica 'SoundSwitch'; Confere ((Acha $PorId 'SoundState').Current.Name -match 'deslig') 'desliga o som'
Clica 'som-taiko'; Confere ((Acha $PorId 'SoundState').Current.Name -notmatch 'deslig') 'escolher um som liga de novo'
$antes = (Acha $PorId 'VolumeText').Current.Name; Clica 'VolumeSlider'; $depois = (Acha $PorId 'VolumeText').Current.Name
Confere ($antes -eq '70%' -and $depois -ne $antes) "o volume muda: $antes para $depois"; Foto '4-som'
Clica 'VoiceSwitch'; Confere ((Acha $PorId 'VoiceSwitch').Current.Name -eq 'Ligar') 'desliga o aviso por voz'
Clica 'VoiceSwitch'; Confere ((Acha $PorId 'VoiceSwitch').Current.Name -eq 'Desligar') 'liga o aviso por voz'
# Atalho: comeca em Ctrl+Shift+1; muda para uma tecla so (com aviso) e volta ao padrao. Rola ate o fim porque numa janela baixa a secao do atalho fica abaixo da dobra.
Rolar 'ConfigPage' 100
Confere ((Acha $PorId 'HotkeyText').Current.Name -eq 'Ctrl + Shift + 1') "atalho padrao: $((Acha $PorId 'HotkeyText').Current.Name)"
Clica 'HotkeyButton'; Start-Sleep 1; [U]::keybd_event(0x4B, 0, 0, 0); [U]::keybd_event(0x4B, 0, 2, 0); Start-Sleep 1
Confere ((Acha $PorId 'HotkeyText').Current.Name -eq 'K') "o atalho vira uma tecla so: $((Acha $PorId 'HotkeyText').Current.Name)"
Confere ((Acha $PorId 'HotkeyWarn').Current.Name -match 'tecla sozinha') 'avisa sobre tecla sozinha'; Foto '4-atalho'
Clica 'HotkeyButton'; Start-Sleep 1
foreach ($k in 0x11, 0x10, 0x31) { [U]::keybd_event($k, 0, 0, 0) }; foreach ($k in 0x31, 0x10, 0x11) { [U]::keybd_event($k, 0, 2, 0) }; Start-Sleep 1
Confere ((Acha $PorId 'HotkeyText').Current.Name -eq 'Ctrl + Shift + 1') "volta ao atalho padrao: $((Acha $PorId 'HotkeyText').Current.Name)"
Clica 'ConfigButton'; [void](Acha $PorId 'wooden-katana')
$salvo = Get-Content (Join-Path $env:APPDATA 'ShinobiScroll/config.json') -Raw
Confere ($salvo -match '"Chime":"taiko"' -and $salvo -notmatch '"Volume":70[,}]') 'guarda o som e o volume'
Clica 'CreditsButton'; [void](Acha $PorId 'CreditsAuthor'); $d = (Acha $PorId 'DataDate').Current.Name; Confere ($d -match '^Dados d') "dados: $d"; Foto '5-creditos'; Clica 'CreditsClose'; [void](Acha $PorId 'wooden-katana')

# Seguranca: nada no cache pode ser imagem ou texto aberto. O catalogo baixado tem que estar cifrado.
$cache = Join-Path $env:LOCALAPPDATA 'ShinobiScroll'
$arquivos = Get-ChildItem $cache -Recurse -File
Write-Host "cache: $(($arquivos | ForEach-Object { $_.FullName.Substring($cache.Length) + '(' + $_.Length + ')' }) -join ', ')"
function Inicio($arq) { $f = [IO.File]::OpenRead($arq); $b = New-Object byte[] 4; [void]$f.Read($b, 0, 4); $f.Close(); return $b }
$abertas = $arquivos | Where-Object { $_.Extension -in '.png', '.jpg', '.jpeg', '.gif' -or ((Inicio $_.FullName)[0] -eq 0x89 -and (Inicio $_.FullName)[1] -eq 0x50) }
Confere (-not $abertas) "cache sem imagens abertas (achei: $($abertas.Name -join ', '))"
$imgs = $arquivos | Where-Object { $_.FullName -like '*\imagens\*' }
# O site as vezes recusa as maquinas do GitHub, entao pode nao haver imagens; se houver, tem que ser .dat cifrado.
Write-Host "imagens em cache: $($imgs.Count)"
Confere (($imgs | Where-Object { $_.Extension -ne '.dat' }).Count -eq 0) 'as imagens em cache (se houver) tem nome .dat embaralhado'
if ($d -match '^Dados d') {
  $cat = Join-Path $cache 'catalogo.json'
  Confere ((Inicio $cat)[0] -ne 0x7B) 'o catalogo baixado fica cifrado, nao comeca com {'
  Foto '7-cache-cifrado'
}
Clica 'CompactButton'; Start-Sleep 1; Foto '6-compacta'
Clica 'CloseButton'; Confere ($app.WaitForExit(5000)) 'fecha'

# A contagem continua ao reabrir.
$app = Start-Process (Resolve-Path $Exe) -PassThru
$janela = Janela 'tempo-gafuki'
Confere ((Tempo 'gafuki') -match '^(9|8):\d\d$') "a contagem continua ao reabrir: $(Tempo 'gafuki')"
$jogo.Kill(); $janela = Janela 'Waiting'
Confere $true 'o jogo fechou, volta a esperar'
foreach ($vez in 1..6) {
  $jogo = AbreJogo; $janela = Janela 'tempo-gafuki'
  $jogo.Kill(); $janela = Janela 'Waiting'
}
Confere $true 'abriu e fechou o jogo mais 6 vezes'
$app.Kill()
Write-Host 'tudo certo'
