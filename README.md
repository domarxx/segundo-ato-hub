# Segundo Ato YTDLP Simple

Interface gráfica minimalista, nativa para Windows e com identidade visual **Segundo Ato**, reunindo o motor **[yt-dlp](https://github.com/yt-dlp/yt-dlp)** (downloads) e o **[FFmpeg](https://github.com/yt-dlp/FFmpeg-Builds)** (conversão de arquivos) em um único executável portátil (~210 KB).

<p align="center">
  <img src="assets/preview.png" alt="Segundo Ato YTDLP Simple — Interface principal" width="640" />
</p>

## Recursos

### Sites suportados
Por usar o motor **`yt-dlp`**, o app funciona com **mais de 1.000 sites** — além de um extrator genérico para a maioria das páginas com vídeo ou áudio embutido (HTML5, HLS/M3U8, DASH). Entre os principais:
- **Vídeo e redes sociais:** YouTube (vídeos, Shorts e playlists), Instagram (Reels/Stories), TikTok, X (Twitter), Facebook, Vimeo, Twitch, Reddit, LinkedIn, Pinterest, Dailymotion e Rumble.
- **Áudio:** SoundCloud, Bandcamp, Mixcloud e podcasts públicos.
- **Lista completa:** [supportedsites.md no repositório oficial do yt-dlp](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md).

> **Nota:** Conteúdos protegidos por DRM (como Netflix, Prime Video, Disney+ e similares) não são suportados. Para vídeos privados ou com restrição de idade, use a opção **Cookies do navegador** em *Avançado*.

### Aba BAIXAR (`yt-dlp`)
- **Fluxo direto:** cole o link, escolha a pasta, selecione o formato e clique em **BAIXAR**.
- **Todos os formatos do `yt-dlp`:**
  - **Vídeo:** MP4 (compatível H.264/AAC), Melhor original, MP4 (original), MKV, WEBM, MOV, AVI, FLV e GIF.
  - **Áudio:** MP3, M4A, WAV, FLAC, OPUS, AAC, OGG/Vorbis, ALAC e Áudio original.
- **Qualidade e streams do link:** presets rápidos (4K, 2K, 1080p, 720p, 480p, 360p) ou clique em **Formatos** para listar e escolher qualquer stream específico oferecido pelo `yt-dlp`.
- **Fila / Lote:** botão **Lote** para colar vários links (1 por linha) e baixar em sequência.
- **Opções avançadas (recolhível):**
  - Cortar trecho específico (`--download-sections` — início/fim)
  - Legendas (`--write-subs`, `--embed-subs`, `.srt` e automáticas em PT/EN)
  - Cookies do navegador (`--cookies-from-browser`: Chrome, Edge, Firefox, Brave, Opera, Vivaldi)
  - SponsorBlock (`--sponsorblock-remove`)
  - Embutir capa e metadados (`--embed-thumbnail --embed-metadata`)
  - Dividir vídeo por capítulos (`--split-chapters`)
  - Limite de velocidade (`-r`), Proxy (`--proxy`) e padrão personalizado de nome (`-o`)
- **Atualizar `yt-dlp`:** botão de 1 clique (`yt-dlp -U`).

### Aba CONVERTER (`FFmpeg`)
- **Arraste e solte (Drag & Drop)** ou selecione 1 ou vários arquivos em fila.
- **Formatos de vídeo:** MP4 (H.264/AAC universal), MP4 (H.265/HEVC compacto), MP4 Remux instantâneo (sem recodificar), **MOV ProRes 422** (edição DaVinci Resolve/Premiere), MKV, WEBM (VP9), AVI e **GIF animado** (com paleta otimizada).
- **Extração e conversão de áudio:** MP3 (320k), WAV (PCM 16-bit), FLAC (Lossless), M4A (AAC 256k), OPUS e OGG.
- **Ajustes rápidos:** qualidade/compressão (CRF 18 / 23 / 28 / Copy), resolução (4K, 1080p, 720p, 480p, **Vertical 1080x1920 Reels/Shorts**), FPS (60/30/24), rotação (90°/180°), corte de trecho (início/fim) e áudio (manter, normalizar `loudnorm` ou mudo).
- **Progresso real** via `ffprobe` + `-progress pipe:1`, sem nunca sobrescrever o arquivo original.

### Auto-setup transparente & Auto-update
- **Dependências automáticas:** em PCs sem `yt-dlp` ou `FFmpeg`, o app exibe um aviso claro com links oficiais no GitHub e só baixa os binários em `%LOCALAPPDATA%\YTDlpSimple\bin\` após confirmação.
- **Aviso de nova versão:** ao abrir, verifica silenciosamente se há uma versão SemVer mais nova neste repositório (Releases ou Tags) e permite atualizar o `.exe` com 1 clique.

## Como usar
Baixe a versão mais recente (`Segundo-Ato-YTDLP-Simple.exe`) na página de **[Releases](https://github.com/domarxx/segundo-ato-ytdlp-simple/releases/latest)** e execute diretamente no Windows 10/11 (não precisa instalar).

> **Aviso do Windows SmartScreen:** Como o executável é open-source e não possui certificado comercial de assinatura digital (*Code Signing*), o Windows pode exibir *"O Windows protegeu o computador"* na primeira execução. Clique em **Mais informações** → **Executar assim mesmo** (ou compile localmente a partir do código-fonte abaixo).

## Como compilar do zero (Zero-Dependency)
Não precisa instalar Visual Studio, .NET SDK, Node ou Python — usa o compilador `csc.exe` nativo do Windows:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
```

## Versionamento
Segue **Semantic Versioning (SemVer)** — versão atual: **`2.7.0`** (ver `VERSION`).

## Créditos
- Motor de download: [yt-dlp/yt-dlp](https://github.com/yt-dlp/yt-dlp)
- Conversão e processamento: [yt-dlp/FFmpeg-Builds](https://github.com/yt-dlp/FFmpeg-Builds)
- Identidade visual: **Segundo Ato**
