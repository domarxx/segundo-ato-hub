# Segundo Ato YTDLP Simple

Interface gráfica minimalista, nativa para Windows e com identidade visual **Segundo Ato**, construída sobre o [yt-dlp](https://github.com/yt-dlp/yt-dlp).

## Recursos
- **Simples e direto:** cole o link, escolha a pasta, selecione o formato e clique em **BAIXAR**.
- **Todos os formatos do `yt-dlp`:**
  - **Vídeo:** MP4 (compatível H.264/AAC), Melhor original, MP4 (original), MKV, WEBM, MOV, AVI, FLV e GIF.
  - **Áudio:** MP3, M4A, WAV, FLAC, OPUS, AAC, OGG/Vorbis, ALAC e Áudio original.
- **Qualidade e streams do link:** presets rápidos (4K, 2K, 1080p, 720p, 480p, 360p) ou clique em **Formatos** para listar e escolher qualquer stream específico oferecido pelo `yt-dlp`.
- **Auto-setup transparente:** executável portátil único (~131 KB). Em PCs sem `yt-dlp` ou `FFmpeg`, exibe um aviso claro com links para os repositórios oficiais no GitHub e baixa os binários em `%LOCALAPPDATA%\YTDlpSimple\bin\` somente após confirmação do usuário.

## Como usar
Baixe e execute [`dist/Segundo Ato YTDLP Simple.exe`](dist/Segundo%20Ato%20YTDLP%20Simple.exe) no Windows 10/11.

## Como compilar do zero (Zero-Dependency)
Não precisa instalar Visual Studio, .NET SDK, Node ou Python — usa o compilador `csc.exe` nativo do Windows:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
```

O executável é gerado em `dist\Segundo Ato YTDLP Simple.exe`.

## Créditos
- Motor de download: [yt-dlp/yt-dlp](https://github.com/yt-dlp/yt-dlp)
- Conversão e muxing: [yt-dlp/FFmpeg-Builds](https://github.com/yt-dlp/FFmpeg-Builds)
- Identidade visual: **Segundo Ato**
