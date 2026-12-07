# AGENTS.md — YTDLP_GUI (`Segundo Ato YTDLP Simple`)

## 1. Visão Geral e Stack
- **Propósito:** Interface gráfica minimalista, nativa e portátil para Windows com estética **Segundo Ato**, reunindo **downloads via `yt-dlp`** (todos os formatos, streams, fila, corte, legendas, cookies, SponsorBlock, metadados, capítulos, proxy/velocidade, auto-update), **conversão de mídia via `FFmpeg`** (H.264, H.265/HEVC, ProRes 422, remux, GIF otimizado, extração de áudio, resolução/Reels, FPS, rotação, corte, loudnorm, drag-and-drop) e **cópia de pastas gigantes do Google Drive via `rclone`** (público e privado via OAuth somente-leitura, estimativa rápida de peso/espaço em disco e retomada automática).
- **Stack:** C# 5 (.NET Framework 4.x / WinForms), compilado diretamente com o `csc.exe` nativo do Windows (`Zero-Dependency`, sem SDK externo, sem Node/Python em runtime).
- **Dependências de runtime:** Auto-gerenciadas via `ToolManager` (`bin\` ao lado do `.exe` → `%LOCALAPPDATA%\YTDlpSimple\bin\` → `PATH` do Windows). Se `yt-dlp.exe`, `ffmpeg.exe` ou `rclone.exe` (sob demanda na aba Drive) faltarem, exibe `DependencyPromptForm` (aviso transparente com links oficiais no GitHub) e baixa/extrai após confirmação.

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
- `src/Brand.cs` — `BrandTheme` (paleta `/crm`: `#050507`, glass translúcido, `#E11D3B`), `CrmBackdropRenderer`, `MotionEase`, `SvgPathParser` e `BrandAssets` (`Urbanist-Black.ttf` display + `Segoe UI` / `Segoe UI Semibold` TrueType + logo horizontal 1 linha `SegundoAto_Negativo.svg`).
- `src/Controls.cs` — Controles 100% desenhados em GDI/GDI+ sobre o backdrop glass: `GlassPanel`, `CrispLabel`, `BrandHeader`, `ElasticSegmentedControl`, `IconButton`, `ChipButton` (qualidade/rotação/FPS 1-clique), `RangeTrimSlider`, `PillButton`, `StyledTextBox`, `CleanSelectBox`, `CleanCheckBox`, `CleanProgressBar` e `NativeFolderDialog`.
- `src/Tools.cs` — `AppInfo`, `AppUpdateChecker`, `UpdateAvailableForm`, `ToolManager` e `DependencyPromptForm`.
- `src/Program.cs` — Entry point (`Program`) e `MainForm` frameless com cantos arredondados nativos (`DWMWCP_ROUND`), abas **Baixar** e **Converter**, sliders visuais de corte sincronizados com `ffprobe`/`yt-dlp`, botões de ícone, auto-update 1-clique e drag-and-drop global.
- `assets/Urbanist-Black.ttf` — Fonte display oficial (embutida via `/resource:`).
- `assets/SegundoAto_Negativo.svg` — Logotipo oficial horizontal (1 linha) da Segundo Ato (embutido via `/resource:`).
- `assets/segundoato.ico` — Ícone multi-resolução (16–256px) gerado pelo `build.ps1`.
- `build.ps1` — Gera o `.ico` e compila `src\*.cs` em `dist\Segundo Ato YTDLP Simple.exe` (~210 KB).
- `.github/workflows/release.yml` — Workflow automático que compila o `.exe` em `windows-latest` e publica a GitHub Release com `Segundo-Ato-YTDLP-Simple.exe` anexado a cada tag `v*`.
- `VERSION` — Versão atual SemVer (`2.8.0`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos; define apenas `PYTHONIOENCODING=utf-8` nos subprocessos.
- Preferências locais salvas em `%LOCALAPPDATA%\YTDlpSimple\config.txt` e token OAuth somente-leitura do Google Drive em `%LOCALAPPDATA%\YTDlpSimple\rclone.conf`.
- Binários baixados pelo auto-setup ficam isolados em `%LOCALAPPDATA%\YTDlpSimple\bin\`.

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta C# 6+ (`$"..."`, `?.`, `nameof`, `out var`, expression-bodied members). Mantenha todos os `src\*.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1`.
- **Cancelamento:** Usa `taskkill /PID <pid> /T /F` para encerrar `yt-dlp`/`ffmpeg` sem processos órfãos.
- **Versionamento (SemVer):** Ao alterar o projeto, incrementar `VERSION`, `AppInfo.Version` em `src/Tools.cs` e `AssemblyVersion`/`AssemblyFileVersion` em `src/Program.cs` seguindo `MAJOR.MINOR.PATCH`.
