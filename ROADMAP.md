# Roadmap & Backlog de Recursos — Segundo Ato Hub

Lista organizada de ideias e tarefas futuras para próximas versões (`v4.1+`), mantendo as diretrizes do projeto: **zero-dependency**, **motores 100% sob demanda**, **transparência total (links GitHub)** e **UX direta para leigos**.

---

## 1. Streamers & Criadores de Conteúdo

- [x] **Legenda automática local em PT-BR (`whisper.cpp` sob demanda)** *(implementado na `v4.1.0`)*
  - Gerar `.SRT` (pronto para Premiere, CapCut, YouTube) ou queimar legenda direto no vídeo.
  - Download sob demanda do binário + modelo leve (`ggml-small-q5_1.bin`, ~190 MB) com link oficial do GitHub.
- [x] **Converter / Otimizar Assets para OBS** *(implementado na `v4.1.0`)*
  - **Stinger / Alerta transparente:** converter `.MOV` (ProRes 4444 / QuickTime) para `.WEBM` (VP9 + canal Alpha) leve para o OBS.
  - **Gerador de Emotes & Badges Twitch/Discord:** arrastar 1 imagem e gerar automaticamente `112x112`, `56x56` e `28x28` em PNG.
- [x] **Detector de "Momentos de Pico" em VODs / Gravações longas (`FFmpeg`)** *(implementado na `v4.1.0`)*
  - Analisar faixa de áudio (`ebur128`) e gerar `.txt` + log com os timestamps dos maiores picos de volume.
- [ ] **Separação de Áudio / Stems por IA (estilo Moises — 100% local e sob demanda)** *(aguardando binário Windows standalone oficial leve de `demucs.cpp` / ONNX sem PyTorch)*
  - Presets na aba **Mídia** (áudio/vídeo): **2 stems** (`Voz + Instrumental`) e **4 stems** (`Voz / Bateria / Baixo / Outros`).
  - Motor open-source leve sem PyTorch (`demucs.cpp` ou `UVR / MDX-Net` via ONNX, ~80–320 MB sob demanda, com link oficial do GitHub e desinstalação em 1 clique nas Configurações).
- [x] **Limpar áudio de voz / microfone em 1 clique (`FFmpeg`)** *(implementado na `v4.1.0`)*
  - Redução de ruído de fundo (`afftdn`) + normalização padrão de voz (`-14 LUFS` para YouTube/Reels).
- [x] **Baixar trecho exato de VODs (Twitch / YouTube)** *(já disponível via timeline / `--download-sections` na aba Baixar)*
- [x] **Extrair Frame / Thumbnail perfeita (`FFmpeg`)** *(implementado na `v4.1.0` como grade 3x3 de frames)*

---

## 2. Utilitários para Devs (Nova aba opcional `Dev` — ocultável em Configurações)

- [x] **Gerador de Favicon & App Icons em 1 clique (Nativo C# / GDI+)** *(implementado na `v4.1.0`)*
  - Arrastar 1 PNG/SVG e gerar o pacote completo: `favicon.ico` (multi-resolução `16–256px`), `apple-touch-icon.png` (`180x180`), `icon-192.png`, `icon-512.png` e snippet HTML pronto.
- [x] **Port Killer / Monitor de Portas Locais (`localhost`)** *(implementado na `v4.1.0`)*
  - Listar portas ativas comuns de dev (`3000`, `5173`, `8000`, `8080`, `5432`, etc.) com nome do processo + PID e botão **"Liberar porta"** em 1 clique.
- [x] **Inspetor Offline (Zero-Cloud / Privacidade Total)** *(implementado na `v4.1.0`)*
  - Formatar/minificar **JSON**, decodificar **JWT**, **Base64** (texto + arquivo), **UUID v4** e **SHA-256 / MD5**.
- [x] **Otimizador de Mídia para README / PRs / Web** *(implementado na `v4.1.0`)*
  - Preset rápido **"Demo para GitHub / PR"**: converte gravação de tela em `.MP4` ultra leve.
- [x] **Limpeza rápida de pastas pesadas de dev** *(implementado na `v4.1.0`)*
  - Escanear uma pasta de projetos e listar quanto espaço `node_modules`, `.next`, `dist`, `.venv` e `bin/obj` estão ocupando, com remoção em lote.

---

## 3. Clipes & Gaming (Opcional / Sob demanda)

- [x] **Mixar ou escolher trilhas de áudio (OBS / ShadowPlay)** *(implementado na `v4.1.0`)* — juntar Jogo + Mic + Discord em uma única faixa para tocar corretamente no Discord/Windows.
- [x] **Vertical 9:16 com fundo blur** *(implementado na `v4.1.0`)* — gameplay centralizada + fundo desfocado para Reels/TikTok/Shorts.
- [x] **Juntar clipes em compilado** *(implementado na `v4.1.0`)* — concatenar vários clipes da fila em um único vídeo.

---

## Prioridade Sugerida para a Próxima Sessão
1. **OBS Assets (`.MOV` → `.WEBM` alpha + Emotes Twitch)** e **Limpeza de Voz (`-14 LUFS` + ruído)** — usam o `FFmpeg` já integrado (baixo esforço, alto impacto).
2. **Gerador de Favicon/App Icons** + **Port Killer `localhost`** — 100% nativos em C# (zero download extra).
3. **Legenda automática (`whisper.cpp`)** — feature estrela da `v4.2` / `v5.0`.
