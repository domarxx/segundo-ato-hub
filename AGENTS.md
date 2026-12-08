# AGENTS.md — Segundo Ato Hub (`domarxx/segundo-ato-hub`)

## 1. Visão Geral e Stack
- **Propósito:** Hub minimalista, nativo e portátil para Windows com estética **Segundo Ato**, reunindo **downloads via `yt-dlp` e `gallery-dl`** (vídeos, áudios, imagens/galerias/CBZ/ZIP), **conversão/otimização via `FFmpeg`** (vídeo, áudio, imagens WebP/JPG/PNG/AVIF, CBZ e tamanho alvo 2-pass) e **transferências/integridade multi-nuvem via `rclone`** (`Google Drive`, `OneDrive`, `Dropbox` e `Zoho WorkDrive`).
- **Stack:** C# 5 (.NET Framework 4.x / WinForms), compilado diretamente com o `csc.exe` nativo do Windows (`Zero-Dependency`, sem SDK externo, sem Node/Python em runtime).
- **Dependências de runtime:** 100% sob demanda via `ToolManager` (`bin\` ao lado do `.exe` → `%LOCALAPPDATA%\SegundoAtoHub\bin\` → `PATH` do Windows, com migração incremental de `%LOCALAPPDATA%\YTDlpSimple`). Se `yt-dlp.exe`, `ffmpeg.exe`, `rclone.exe` ou `gallery-dl.exe` faltarem ao acionar uma ação, exibe `DependencyPromptForm` e baixa/extrai após confirmação.

## 2. Comandos de Build e Execução
- **Compilar executável portátil (`dist/Segundo Ato Hub.exe`):**
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
  ```
- **Executar:**
  ```powershell
  & ".\dist\Segundo Ato Hub.exe"
  ```
- **Pré-visualizar o diálogo de confirmação de dependências ou de nova versão:**
  ```powershell
  & ".\dist\Segundo Ato Hub.exe" --test-setup
  & ".\dist\Segundo Ato Hub.exe" --test-update
  ```

## 3. Arquitetura e Arquivos
- `src/Brand.cs` — `BrandTheme` (paleta `/crm`: `#050507`, glass translúcido, `#E11D3B`), `CrmBackdropRenderer`, `MotionEase`, `SvgPathParser` e `BrandAssets` (`Urbanist-Black.ttf` display + `Segoe UI` / `Segoe UI Semibold` TrueType + logo horizontal 1 linha `SegundoAto_Negativo.svg`).
- `src/Controls.cs` — Controles 100% desenhados em GDI/GDI+ sobre o backdrop glass: `GlassPanel`, `CrispLabel` (com `LabelIconKind` vetorial para Origem/Destino), `BrandHeader`, `ElasticSegmentedControl`, `IconButton`, `ChipButton`, `RangeTrimSlider`, `PillButton`, `StyledTextBox`, `CleanSelectBox`, `CleanCheckBox`, `CleanProgressBar` e `NativeFolderDialog`.
- `src/Tools.cs` — `AppInfo`, `AppUpdateChecker`, modelos de job (`YtDlpJobOptions`, `FfmpegJobOptions`, `RcloneJobOptions`, `CloudProvider`) e `ToolManager` (`yt-dlp`, `FFmpeg`, `rclone`, parser multi-nuvem com detecção de links públicos não suportados, API de e-mail/nome de pasta do Google Drive e argumentos).
- `src/Dialogs.cs` — Classe base `BrandedDialogForm` (backdrop, DWM dark caption, top bar e footer compartilhados) + `DependencyPromptForm`, `UpdateAvailableForm`, `PortBlockedPromptForm` e `ConfirmCloseBusyForm`.
- `src/Program.cs` — Entry point (`Program.Main`) e núcleo da `partial class MainForm` (janela frameless `DWMWCP_ROUND`, persistência de posição multi-monitor, confirmação de fechamento em atividade, header, abas, `ReflowLayout`, `LoadConfig`/`SaveConfig`, auto-update, auto-setup, atualização conjunta dos motores, `RunToolProcess`, `BeginBusyState`/`EndBusyState`).
- `src/MainForm.Download.cs` — Aba **Baixar** (`yt-dlp`), painel Avançado recolhível, timeline visual e parser de streams JSON.
- `src/MainForm.Convert.cs` — Aba **Converter** (`FFmpeg`), presets, drag-and-drop e duração via `ffprobe`.
- `src/MainForm.Drive.cs` — Aba **Drive** (`rclone`), seletor multi-nuvem (`Google Drive`, `OneDrive`, `Dropbox`, `Zoho`), OAuth independente por nuvem, recuperação da porta `53682`, Origem e Destino unificados (`Nuvem → PC`, `Nuvem → Nuvem` e `PC → Nuvem`), auto-probe de nomes e peso nos títulos, dicas flutuantes explícitas de limitações, guardrails de conexões (`2x`–`12x`), `Manter pasta / Só arquivos` e verificação de integridade (`rclone check`).
- `assets/Urbanist-Black.ttf` — Fonte display oficial (embutida via `/resource:`).
- `assets/SegundoAto_Negativo.svg` — Logotipo oficial horizontal (1 linha) da Segundo Ato (embutido via `/resource:`).
- `assets/segundoato.ico` — Ícone multi-resolução (16–256px) gerado pelo `build.ps1`.
- `build.ps1` — Gera o `.ico` e compila `src\*.cs` em `dist\Segundo Ato Hub.exe`.
- `.github/workflows/release.yml` — Workflow automático que compila o `.exe` em `windows-latest` e publica a GitHub Release com `Segundo-Ato-Hub.exe` anexado a cada tag `v*`.
- `VERSION` — Versão atual SemVer (`3.5.0`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos; define apenas `PYTHONIOENCODING=utf-8` nos subprocessos.
- Preferências locais salvas em `%LOCALAPPDATA%\SegundoAtoHub\config.txt` e token OAuth do Google Drive em `%LOCALAPPDATA%\SegundoAtoHub\rclone.conf` (migrados automaticamente do diretório legado `YTDlpSimple`).
- Binários baixados pelo auto-setup ficam isolados em `%LOCALAPPDATA%\SegundoAtoHub\bin\`.

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta C# 6+ (`$"..."`, `?.`, `nameof`, `out var`, expression-bodied members). Mantenha todos os `src\*.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1`.
- **Cancelamento:** Usa `taskkill /PID <pid> /T /F` para encerrar `yt-dlp`/`ffmpeg` sem processos órfãos.
- **Versionamento (SemVer):** Ao alterar o projeto, incrementar `VERSION`, `AppInfo.Version` em `src/Tools.cs` e `AssemblyVersion`/`AssemblyFileVersion` em `src/Program.cs` seguindo `MAJOR.MINOR.PATCH`.
