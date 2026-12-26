# Segundo Ato Hub

Hub de ferramentas de mídia, arquivos, nuvem e produção criativa, nativo para Windows e com identidade visual **[Segundo Ato](https://2ato.com.br)**. Um único executável portátil (~500 KB) baixa as ferramentas conforme o uso.

<p align="center">
  <img src="assets/preview.png" alt="Segundo Ato Hub — Interface principal" width="640" />
</p>

## Navegação na versão 5.0.0

Escolha a aba e o tipo de tarefa. Clique na seta ao lado do título para ver a dica. Ela volta a ficar oculta ao trocar de aba. Os campos se adaptam à seleção: por exemplo, o intervalo de páginas só aparece ao extrair páginas de um PDF. **Ver detalhes** abre o registro da tarefa.

| Atalho | Ação |
| --- | --- |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Avançar / voltar entre abas visíveis |
| `Ctrl+1` a `Ctrl+6` | Abrir uma aba pela posição visível |
| `F1` | Mostrar ou ocultar a dica |
| `Ctrl+L` | Abrir ou fechar os detalhes |

## Recursos

### Aba BAIXAR (`yt-dlp` · `gallery-dl` · `aria2c`)
- **3 modos claros em chips (com detecção automática):**
  - **Vídeo / Áudio (`yt-dlp`):** mais de 1.000 sites (YouTube, Instagram, TikTok, X, Vimeo, SoundCloud, etc.), formatos MP4/MKV/WEBM/MOV/GIF/MP3/WAV/FLAC/M4A/OPUS, streams, fila em lote, corte visual por timeline, legendas, cookies, SponsorBlock e tamanho máximo em MB (`TAM. MÁX`).
  - **Imagens / Galerias (`gallery-dl`):** baixa galerias inteiras (Instagram, Pinterest, Behance, ArtStation, X, Reddit, Flickr) em pasta, `.cbz`, `.zip` ou convertendo direto para `WebP`, `JPG` ou `PNG`.
  - **Arquivo / Torrent (`aria2c`):** detecta automaticamente links `magnet:?`, arquivos `.torrent` e downloads diretos pesados (`.zip`, `.iso`, `.exe`, etc.) com aceleração multi-conexão automática.

### Aba MÍDIA (`FFmpeg` · `ffprobe` · `Real-ESRGAN` · `whisper.cpp`)
- **Interface inteligente por contexto:** ao escolher ou arrastar vídeo, áudio, imagem ou `.cbz`, o Hub filtra automaticamente os formatos e controles que fazem sentido para aquele tipo de arquivo.
- **Inspeção técnica automática (`ffprobe`):** assim que você carrega o arquivo, o título da Origem já exibe resolução, duração, codec e tamanho real (com detalhes completos no tooltip), e o Destino mostra uma prévia viva do resultado.
- **Criadores & Streamers:** **Legenda automática local em PT-BR (`whisper.cpp` `.SRT` ou embutida)**, **WEBM Transparente OBS (`VP9 Alpha`)**, **Emotes Twitch (`112/56/28px`)**, **Detector de picos de áudio (VODs)**, **Limpar Voz (`afftdn` + `-14 LUFS`)**, **Grade 3×3 de thumbnails**, **Vertical 9:16 com fundo Blur**, **Mixar trilhas OBS**, **Juntar clipes**, **Demo GitHub/PR**, **Favicon + App Icons (`.ico` + `180/192/512`)**, tamanho alvo (`TAM. MÁX`), corte de silêncio e **Upscale IA 2x/4x (`Real-ESRGAN`)**.

### Aba ARQUIVOS (`7-Zip CLI` · `pdfcpu`)
- **Drag & Drop inteligente:** arrastar `.pdf` ou `.zip`/`.7z`/`.rar`/`.tar.gz`/`.iso` abre automaticamente na aba Arquivos.
- **Compactar / Extrair (`7-Zip CLI`):** extrair `.zip`, `.7z`, `.rar`, `.tar.gz`, `.iso` ou criar `.zip`/`.7z` com suporte a senha opcional.
- **Ferramentas PDF (`pdfcpu`):** comprimir PDF, juntar vários PDFs em um só, dividir páginas individuais ou extrair intervalos (ex.: `1-3, 5`).

### Aba DRIVE (`rclone` — Google Drive, OneDrive, Dropbox e Zoho)
- **Multi-nuvem independente:** 3 fluxos automáticos (`Nuvem → PC`, `Nuvem → Nuvem`, `PC → Nuvem`), histórico de links recentes, 1 clique no último par, cronômetro, verificação de integridade (`rclone check`) e auto-recuperação da porta `53682`.

### Aba ADOBE (`Gerenciador de Extensão CEP`)
- **Detecção automática inteligente:** detecta o Adobe After Effects instalado no PC e oculta automaticamente a aba se não houver instalação Adobe (pode ser reativada em Configurações).
- **Instalador e gerenciador da extensão:** instala/atualiza pacotes `.zxp`/`.zip` direto na pasta CEP (`%APPDATA%\Adobe\CEP\extensions`), ativa o modo desenvolvedor CEP (`PlayerDebugMode=1` via `HKCU`, sem Admin), abre a pasta CEP, desinstala e inicia o After Effects.

### Aba DEV (Opcional · 100% Nativa)
- **Portas (`localhost`):** lista portas TCP em escuta (`3000`, `5173`, `8080`, `5432`, etc.) com PID/processo e botão **Liberar porta**.
- **Inspetor Offline:** formatar/minificar JSON, decodificar JWT, Base64 (texto/arquivo), UUID v4 e SHA-256/MD5 localmente.
- **Limpeza Dev:** escaneia `node_modules`, `.next`, `dist`, `.venv` e `bin/obj` e remove selecionados em lote.

### Configurações (`⚙`), Transparência & Modo Portátil Inteligente
- **Transparência total:** todos os motores mostram nome, tamanho real no disco e link direto para o repositório oficial no GitHub antes e depois do download.
- **Gerenciador de pacotes em sanfona:** visualize, abra a pasta, desinstale pacotes locais individualmente/em lote ou remova pacotes globais do `PATH` via WinGet (com aviso explícito).
- **Modo portátil inteligente:** salva em `dados\` ao lado do `.exe` em pastas portáteis/pendrives, ou em `%LOCALAPPDATA%\SegundoAtoHub\` quando executado em Downloads/Desktop/Program Files ou em instalações existentes.
- **Personalização:** oculte ou exiba abas à vontade e atualize todos os motores instalados ou o próprio Hub em 1 clique.

## Como usar
Baixe a versão mais recente (`Segundo-Ato-Hub.exe`) na página de **[Releases](https://github.com/domarxx/segundo-ato-hub/releases/latest)** e execute diretamente no Windows 10/11 (não precisa instalar).

> **Aviso do Windows SmartScreen:** Como o executável é open-source e não possui certificado comercial de assinatura digital (*Code Signing*), o Windows pode exibir *"O Windows protegeu o computador"* na primeira execução. Clique em **Mais informações** → **Executar assim mesmo** (ou compile localmente abaixo).

## Como compilar do zero (Zero-Dependency)
Não precisa instalar Visual Studio, .NET SDK, Node ou Python — usa o compilador `csc.exe` nativo do Windows:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
```

O executável portátil será gerado em `dist\Segundo Ato Hub.exe`.

Para testar as seis abas com configurações temporárias, após compilar:

```powershell
powershell -NoProfile -STA -ExecutionPolicy Bypass -File ".\tests\ui.ps1"
```
