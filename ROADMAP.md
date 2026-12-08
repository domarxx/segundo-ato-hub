# Roadmap & Backlog de Recursos — Segundo Ato Hub

Lista organizada de ideias e tarefas futuras para próximas versões (`v4.1+`), mantendo as diretrizes do projeto: **zero-dependency**, **motores 100% sob demanda**, **transparência total (links GitHub)** e **UX direta para leigos**.

---

## 1. Streamers & Criadores de Conteúdo

- [ ] **Gravador de Tela estilo GifCam (baseado no `GifCam.exe` da pasta)**
  - **Referência obrigatória:** usar o arquivo `GifCam.exe` presente na pasta como base fiel de funcionamento e UX (janela-moldura transparente redimensionável que funciona como uma "câmera" sobre qualquer região da tela).
  - Reproduzir o fluxo direto (`Rec / Frame / Edit / Save`), seleção de FPS (`10 / 16 / 33 fps`), captura de cursor e exportação em **GIF otimizado**, **WebP animado** ou **MP4 leve** com a estética Segundo Ato.
- [ ] **Legenda automática local em PT-BR (`whisper.cpp` sob demanda)**
  - Gerar `.SRT` (pronto para Premiere, CapCut, YouTube) ou queimar legenda direto no vídeo.
  - Download sob demanda do binário + modelo leve (`small`/`medium` quantizado) com link oficial do GitHub.
- [ ] **Converter / Otimizar Assets para OBS**
  - **Stinger / Alerta transparente:** converter `.MOV` (ProRes 4444 / QuickTime) para `.WEBM` (VP9 + canal Alpha) leve para o OBS.
  - **Gerador de Emotes & Badges Twitch/Discord:** arrastar 1 imagem e gerar automaticamente os tamanhos padrão (`112x112`, `56x56`, `28x28` e `72/36/18`) em PNG otimizado.
- [ ] **Detector de "Momentos de Pico" em VODs / Gravações longas (`FFmpeg`)**
  - Analisar faixa de áudio de gravações de OBS/VOD e listar timestamps de picos de volume (gritos, risadas, clutch) com opção de exportar os trechos automaticamente.
- [ ] **Limpar áudio de voz / microfone em 1 clique (`FFmpeg`)**
  - Redução de ruído de fundo (`afftdn`) + normalização padrão de voz (`-14 LUFS` para YouTube/Reels).
- [ ] **Baixar trecho exato de VODs (Twitch / YouTube)**
  - Fluxo simplificado na aba **Baixar** para informar apenas `Início` e `Fim` (ex.: `01:42:10` → `01:44:00`) sem baixar horas de live.
- [ ] **Extrair Frame / Thumbnail perfeita (`FFmpeg`)**
  - Extrair frame exato em PNG sem perda ou gerar grade de 6–9 frames do vídeo para escolher a melhor capa.

---

## 2. Utilitários para Devs (Nova aba opcional `Dev` — ocultável em Configurações)

- [ ] **Gerador de Favicon & App Icons em 1 clique (Nativo C# / GDI+)**
  - Arrastar 1 PNG/SVG e gerar o pacote completo: `favicon.ico` (multi-resolução `16–256px`), `apple-touch-icon.png` (`180x180`), `icon-192.png`, `icon-512.png` e snippet HTML pronto.
- [ ] **Port Killer / Monitor de Portas Locais (`localhost`)**
  - Listar portas ativas comuns de dev (`3000`, `5173`, `8000`, `8080`, `5432`, etc.) com nome do processo + PID e botão **"Liberar porta"** em 1 clique (sem precisar abrir terminal com `netstat` + `taskkill`).
- [ ] **Inspetor Offline (Zero-Cloud / Privacidade Total)**
  - Ferramentas rápidas em chips sem sair do PC (nada enviado para sites externos):
    - Formatar / minificar / validar **JSON**;
    - Decodificar **JWT** (header + payload + expiração);
    - **Base64** (texto e imagem → Data URI);
    - Gerar **UUID v4**, **SHA-256 / MD5** de arquivos (arrastar para conferir checksum de downloads).
- [ ] **Otimizador de Mídia para README / PRs / Web**
  - Preset rápido **"Demo para GitHub / PR"**: converte gravação de tela em `.MP4` ultra leve (< 10 MB) ou `.GIF` otimizado com paleta reduzida.
- [ ] **Limpeza rápida de pastas pesadas de dev**
  - Escanear uma pasta de projetos e listar quanto espaço `node_modules`, `.next`, `dist`, `.venv` e `bin/obj` estão ocupando, com opção de limpar os selecionados em lote.

---

## 3. Clipes & Gaming (Opcional / Sob demanda)

- [ ] **Mixar ou escolher trilhas de áudio (OBS / ShadowPlay)** — juntar Jogo + Mic + Discord em uma única faixa para tocar corretamente no Discord/Windows.
- [ ] **Vertical 9:16 com fundo blur** — gameplay centralizada + fundo desfocado para Reels/TikTok/Shorts.
- [ ] **Juntar clipes em compilado** — concatenar vários clipes da fila em um único vídeo.

---

## Prioridade Sugerida para a Próxima Sessão
1. **Gravador de Tela estilo GifCam** — utilitário direto para gravar tela e mandar para clientes/PRs em GIF/WebP/MP4.
2. **OBS Assets (`.MOV` → `.WEBM` alpha + Emotes Twitch)** e **Limpeza de Voz (`-14 LUFS` + ruído)** — usam o `FFmpeg` já integrado (baixo esforço, alto impacto).
3. **Gerador de Favicon/App Icons** + **Port Killer `localhost`** — 100% nativos em C# (zero download extra).
4. **Legenda automática (`whisper.cpp`)** — feature estrela da `v4.2` / `v5.0`.
