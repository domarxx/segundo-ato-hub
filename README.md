# Segundo Ato Hub

Hub minimalista de ferramentas de mídia, nativo para Windows e com identidade visual **[Segundo Ato](https://2ato.com.br)**, reunindo **[yt-dlp](https://github.com/yt-dlp/yt-dlp)** (vídeos/áudios), **[gallery-dl](https://github.com/mikf/gallery-dl)** (imagens/galerias/CBZ), **[FFmpeg](https://github.com/yt-dlp/FFmpeg-Builds)** (conversão/otimização web/tamanho alvo) e **[rclone](https://github.com/rclone/rclone)** (transferências multi-nuvem e integridade) em um único executável portátil (~300 KB).

<p align="center">
  <img src="assets/preview.png" alt="Segundo Ato Hub — Interface principal" width="640" />
</p>

## Recursos

### Sites suportados (Aba Baixar)
Por usar o motor **`yt-dlp`**, o app funciona com **mais de 1.000 sites** — além de um extrator genérico para a maioria das páginas com vídeo ou áudio embutido (HTML5, HLS/M3U8, DASH). Entre os principais:
- **Vídeo e redes sociais:** YouTube (vídeos, Shorts e playlists), Instagram (Reels/Stories), TikTok, X (Twitter), Facebook, Vimeo, Twitch, Reddit, LinkedIn, Pinterest, Dailymotion e Rumble.
- **Áudio:** SoundCloud, Bandcamp, Mixcloud e podcasts públicos.
- **Lista completa:** [supportedsites.md no repositório oficial do yt-dlp](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md).

> **Nota:** Conteúdos protegidos por DRM (como Netflix, Prime Video, Disney+ e similares) não são suportados. Para vídeos privados ou com restrição de idade, use **Cookies** em *Avançado*.

### Aba BAIXAR (`yt-dlp` + `gallery-dl`)
- **Fluxo direto:** cole o link, escolha o destino, selecione formato/qualidade e clique em **BAIXAR ARQUIVO**.
- **Todos os formatos:** MP4 (compatível H.264/AAC), Melhor original, MP4 original, MKV, WEBM, MOV, AVI, FLV, GIF, áudio (MP3, M4A, WAV, FLAC, OPUS, AAC, OGG/Vorbis, ALAC, original) e **Imagens / Galerias (`gallery-dl`)** em pasta, **`.cbz`** ou **`.zip`** (Instagram, Pinterest, Behance, ArtStation, X, Reddit, Flickr, etc.).
- **Streams e Fila em lote:** liste todos os streams individuais do link ou cole múltiplos links em fila.
- **Opções avançadas:** corte visual por timeline (`--download-sections`), legendas (Embutir / `.SRT` / `+Auto`), cookies do navegador, SponsorBlock, capa/metadados, divisão por capítulos, **tamanho alvo em MB (`TAM. MÁX` para Discord/WhatsApp)**, limite de velocidade, proxy e padrão de nome.

### Aba CONVERTER (`FFmpeg`)
- **Drag & Drop** de vídeos, áudios, imagens ou arquivos `.cbz` em fila, sem nunca sobrescrever o arquivo original.
- **Formatos:** MP4 H.264/AAC, MP4 H.265/HEVC, MP4 Remux instantâneo, **MOV ProRes 422** (DaVinci Resolve / Premiere), MKV, WEBM VP9, AVI, **GIF otimizado**, áudio (MP3, WAV, FLAC, M4A, OPUS, OGG), **otimização de imagens para web** (**WebP**, **JPG**, **PNG**, **AVIF** com relatório de economia em `%`) e **CBZ** (otimizar `.cbz` existentes ou empacotar fila de imagens em `.cbz`).
- **Ajustes rápidos:** chips de qualidade (Alta / Padrão / Leve / Copy), **tamanho máximo em MB (`TAM. MÁX` 2-pass para Discord/WhatsApp)**, resolução (até 4K e **Vertical 1080x1920 Reels/Shorts**), mutar, normalizar volume (`loudnorm`), rotação, FPS e corte visual sincronizado com `ffprobe`.

### Aba DRIVE (`rclone` — Multi-nuvem: Google Drive, OneDrive, Dropbox e Zoho)
- **Seletor multi-nuvem:** conecte **Google Drive**, **OneDrive**, **Dropbox** e **Zoho WorkDrive** de forma independente no mesmo `rclone.conf`, com dicas flutuantes claras sobre limitações de links públicos externos.
- **3 fluxos automáticos no mesmo layout:** cole links/caminhos ou escolha/arraste pastas locais para detectar automaticamente:
  - **`Nuvem → PC`** (download retomável);
  - **`Nuvem → Nuvem`** (cópia direta entre pastas ou entre nuvens diferentes via `--server-side-across-configs`);
  - **`PC → Nuvem`** (upload retomável de pastas locais, inclusive arrastando a pasta direto do Explorer).
- **Links recentes & Último par:** botão de histórico (🕒) em Origem e Destino com até 12 links recentes (com nome real da pasta) e restauração em 1 clique do último par `Origem → Destino`.
- **Nomes, peso e cronômetro automáticos:** lê nomes reais e peso em segundo plano, exibe espaço livre em disco e registra o **tempo total** ao concluir qualquer operação (cópia, verificação, download ou conversão).
- **Organização, integridade e log limpo:** escolha **`Manter pasta`** ou **`Só arquivos`**, use o **escudo (✓)** (`rclone check`) para validar integridade e veja resumos claros de erros no `>_` (incluindo `403 cannotCopyFile`), sem poluição de progresso.
- **Auto-recuperação da porta `53682`:** se o Windows/Hyper-V/WSL reservar a porta usada no login OAuth do `rclone`, o app detecta e oferece liberar em 1 clique (Admin).

### Experiência, Auto-setup & Auto-update
- **100% sob demanda:** todos os 4 motores (`yt-dlp`, `FFmpeg`, `rclone` e `gallery-dl`) só pedem download em `%LOCALAPPDATA%\SegundoAtoHub\bin\` na primeira vez que você usa cada recurso; o botão de atualização no topo atualiza todos os motores instalados.
- **Qualidade de vida:** lembra automaticamente a posição da janela (compatível com múltiplos monitores) e pede confirmação antes de fechar se houver download, conversão ou cópia em andamento.
- **Migração automática:** quem atualiza do antigo *YTDLP Simple* tem configurações, binários e login do Drive migrados automaticamente.
- **Atualização em 1 clique:** verifica automaticamente novas Releases neste repositório.

## Como usar
Baixe a versão mais recente (`Segundo-Ato-Hub.exe`) na página de **[Releases](https://github.com/domarxx/segundo-ato-hub/releases/latest)** e execute diretamente no Windows 10/11 (não precisa instalar).

> **Aviso do Windows SmartScreen:** Como o executável é open-source e não possui certificado comercial de assinatura digital (*Code Signing*), o Windows pode exibir *"O Windows protegeu o computador"* na primeira execução. Clique em **Mais informações** → **Executar assim mesmo** (ou compile localmente abaixo).

## Como compilar do zero (Zero-Dependency)
Não precisa instalar Visual Studio, .NET SDK, Node ou Python — usa o compilador `csc.exe` nativo do Windows:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
```

O executável portátil será gerado em `dist\Segundo Ato Hub.exe`.
