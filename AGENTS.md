# AGENTS.md — YTDLP_GUI (`Segundo Ato YTDLP Simple`)

## 1. Visão Geral e Stack
- **Propósito:** Interface gráfica minimalista, nativa e portátil para Windows com estética **Segundo Ato**, reunindo **downloads via `yt-dlp`** (todos os formatos, streams, fila, corte, legendas, cookies, SponsorBlock, metadados, capítulos, proxy/velocidade, auto-update) e **conversão de mídia via `FFmpeg`** (H.264, H.265/HEVC, ProRes 422, remux, GIF otimizado, extração de áudio, resolução/Reels, FPS, rotação, corte, loudnorm, drag-and-drop).
- **Stack:** C# 5 (.NET Framework 4.x / WinForms), compilado diretamente com o `csc.exe` nativo do Windows (`Zero-Dependency`, sem SDK externo, sem Node/Python em runtime).
- **Dependências de runtime:** Auto-gerenciadas via `ToolManager` (`bin\` ao lado do `.exe` → `%LOCALAPPDATA%\YTDlpSimple\bin\` → `PATH` do Windows). Se `yt-dlp.exe` ou `ffmpeg.exe` faltarem, exibe `DependencyPromptForm` (aviso transparente com links oficiais no GitHub) e baixa/extrai após confirmação.

## 2. Comandos de Build e Execução
- **Compilar executável portátil (`dist/Segundo Ato YTDLP Simple.exe`):**
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
  ```
- **Executar:**
  ```powershell
  & ".\dist\Segundo Ato YTDLP Simple.exe"
  ```
- **Pré-visualizar o diálogo de confirmação de dependências ou de nova versão:**
  ```powershell
  & ".\dist\Segundo Ato YTDLP Simple.exe" --test-setup
  & ".\dist\Segundo Ato YTDLP Simple.exe" --test-update
  ```

## 3. Arquitetura e Arquivos
- `src/Brand.cs` — `BrandTheme` (paleta `/crm`: `#050507`, glass translúcido, `#E11D3B`), `CrmBackdropRenderer` (bloom radial discreto, vidro canelado `-34°`, vinheta profunda, grão fino e composição de `GlassPanel` cards), `MotionEase` (curvas `--ease-out`, `--ease-drawer` e `stretch/compress`), `SvgPathParser` e `BrandAssets` (`Urbanist-Black.ttf` display + `Segoe UI` / `Segoe UI Semibold` TrueType nativo sem serrilhado + `SegundoAto_Negativo_Alt.svg`).
- `src/Controls.cs` — Controles 100% desenhados em GDI/GDI+ sobre o backdrop glass: `GlassPanel` (`.crm-surface`), `CrispLabel` (sem franja RGB), `BrandHeader` (logo oficial com rotação contínua de 5s + badge de status em 3 canais), `ElasticSegmentedControl` (réplica 1:1 do `CrmElasticSegmented`), `PillButton` (`scale(0.97)` + `NoWrap`), `StyledTextBox` (com estado `HasError`), `CleanSelectBox`, `CleanCheckBox`, `CleanProgressBar` e `NativeFolderDialog`.
- `src/Tools.cs` — `AppInfo`, `AppUpdateChecker` (verifica Releases + fallback Tags SemVer no GitHub `domarxx/segundo-ato-ytdlp-simple`), `UpdateAvailableForm`, `ToolManager` (resolução de binários, `ProbeDurationSeconds`, `BuildYtDlpArguments`, `BuildFfmpegArguments`, `BuildUniqueOutputPath`) e `DependencyPromptForm`.
- `src/Program.cs` — Entry point (`Program`) e `MainForm` com abas **Baixar** e **Converter**, auto-verificação de nova versão no GitHub com auto-update 1-clique (validação de cabeçalho PE `MZ` + substituição segura via `cmd`), drag-and-drop global, modo lote, painel avançado recolhível, progresso em tempo real e log colapsável.
- `assets/Urbanist-Black.ttf` — Fonte display oficial (embutida via `/resource:`).
- `assets/SegundoAto_Negativo_Alt.svg` — Logotipo oficial do header do Site Segundo Ato (embutido via `/resource:`).
- `assets/segundoato.ico` — Ícone multi-resolução (16–256px) gerado pelo `build.ps1`.
- `build.ps1` — Gera o `.ico` e compila `src\*.cs` em `dist\Segundo Ato YTDLP Simple.exe` (~190 KB).
- `VERSION` — Versão atual SemVer (`2.4.1`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos; define apenas `PYTHONIOENCODING=utf-8` nos subprocessos.
- Preferências locais salvas em `%LOCALAPPDATA%\YTDlpSimple\config.txt`.
- Binários baixados pelo auto-setup ficam isolados em `%LOCALAPPDATA%\YTDlpSimple\bin\`.

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta C# 6+ (`$"..."`, `?.`, `nameof`, `out var`, expression-bodied members). Mantenha todos os `src\*.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1`.
- **Cancelamento:** Usa `taskkill /PID <pid> /T /F` para encerrar `yt-dlp`/`ffmpeg` sem processos órfãos.
- **Versionamento (SemVer):** Ao alterar o projeto, incrementar `VERSION`, `AppInfo.Version` em `src/Tools.cs` e `AssemblyVersion`/`AssemblyFileVersion` em `src/Program.cs` seguindo `MAJOR.MINOR.PATCH`.
