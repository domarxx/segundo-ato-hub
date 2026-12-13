# AGENTS.md — Segundo Ato Hub (`domarxx/segundo-ato-hub`)

## 1. Visão Geral e Stack
- **Propósito:** Hub minimalista, nativo e portátil para Windows com estética **Segundo Ato**, organizado em **6 abas**: **Baixar** (`yt-dlp`, `gallery-dl`, `aria2c`), **Mídia** (`FFmpeg`/`ffprobe`, corte de silêncio, `Real-ESRGAN`, `whisper.cpp` PT-BR, OBS/Clipes/Favicon), **Arquivos** (`7-Zip CLI`, `pdfcpu`), **Drive** (`rclone` multi-nuvem), **Adobe** (After Effects `HUB2ATO`) e **Dev** (Port Killer, Inspetor Offline, Limpeza Dev).
- **Stack:** C# 5 (.NET Framework 4.x / WinForms), compilado diretamente com o `csc.exe` nativo do Windows (`Zero-Dependency`, sem SDK externo, sem Node/Python em runtime).
- **Dependências de runtime:** 100% sob demanda via `ToolManager` (ordem: `bin\` ao lado do `.exe` → `AppDataDir\bin\` → `PATH` do Windows). Suporta **modo portátil inteligente** (`<exeDir>\dados\` em pastas portáteis sem `%LOCALAPPDATA%\SegundoAtoHub\` prévio, ou `%LOCALAPPDATA%\SegundoAtoHub\` caso contrário). Todos os pacotes exibem link oficial do GitHub no prompt e em `SettingsForm`.

## 2. Comandos de Build e Execução
- **Compilar executável portátil (`dist/Segundo Ato Hub.exe`):**
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
  ```
- **Executar:**
  ```powershell
  & ".\dist\Segundo Ato Hub.exe"
  ```
- **Pré-visualizar diálogos:**
  ```powershell
  & ".\dist\Segundo Ato Hub.exe" --test-setup
  & ".\dist\Segundo Ato Hub.exe" --test-update
  ```

## 3. Arquitetura e Arquivos
- `src/Brand.cs` — `BrandTheme` (paleta `/crm`: `#050507`, glass translúcido, `#E11D3B`), `CrmBackdropRenderer`, `MotionEase`, `SvgPathParser` e `BrandAssets` (`Urbanist-Black.ttf` + `Segoe UI` + logo `SegundoAto_Negativo.svg`).
- `src/Controls.cs` — Controles desenhados em GDI/GDI+: `GlassPanel`, `CrispLabel`, `BrandHeader`, `ElasticSegmentedControl` (abas dinâmicas com ícones por rótulo), `IconButton`, `ChipButton`, `RangeTrimSlider`, `PillButton`, `StyledTextBox`, `CleanSelectBox`, `CleanCheckBox`, `CleanProgressBar` e `NativeFolderDialog`.
- `src/Tools.cs` — `AppInfo`, `AppUpdateChecker`, modelos de job e `ToolManager` (resolução/gestão de todos os 8 motores + scripts `HUB2ATO`, modo portátil inteligente, detecção do After Effects, WinGet uninstall, parser multi-nuvem e links oficiais GitHub).
- `src/Dialogs.cs` — Classe base frameless `BrandedDialogForm` (`DWMWCP_ROUND`, botão `×`, backdrop pré-alocado) + `DependencyPromptForm`, `UpdateAvailableForm`, `PortBlockedPromptForm`, `ConfirmCloseBusyForm`, `ConfirmSystemUninstallForm` e `SettingsForm` (sanfona animada 60fps de pacotes, links GitHub, desinstalação local/lote/WinGet e visibilidade das abas).
- `src/Program.cs` — Entry point (`Program.Main`) e núcleo da `partial class MainForm` (janela frameless, abas dinâmicas, auto-ocultação da aba Adobe sem instalação, `⚙ Configurações`, `LoadConfig`/`SaveConfig`, auto-update, auto-setup sob demanda de todos os 8 motores e `RunToolProcess`).
- `src/MainForm.Download.cs` — Aba **Baixar** com 3 chips (`Vídeo / Áudio` via `yt-dlp`, `Imagens / Galerias` via `gallery-dl`, `Arquivo / Torrent` via `aria2c`), detecção automática de `magnet:?`/`.torrent`/`.zip`/`.iso`, painel Avançado recolhível e timeline visual.
- `src/MainForm.Convert.cs` — Aba **Mídia** sensível ao contexto (filtra formatos por tipo `video`/`audio`/`image`/`cbz`), inspeção `ffprobe` automática no cabeçalho de Origem, prévia viva no Destino, corte automático de silêncio (`FFmpeg`), Upscale IA 2x/4x (`Real-ESRGAN`) e roteamento inteligente de Drag & Drop (`.pdf`/compactados → `Arquivos`, pastas → `Drive`, mídia → `Mídia`).
- `src/MainForm.Files.cs` — Aba **Arquivos** com chips táteis (sem dropdowns): **Compactar / Extrair** (`7-Zip CLI` `.zip`, `.7z`, `.rar`, `.tar.gz`, `.iso` + senha opcional) e **Ferramentas PDF** (`pdfcpu` comprimir, juntar, dividir e extrair páginas).
- `src/MainForm.Drive.cs` — Aba **Drive** (`rclone` multi-nuvem: Google Drive, OneDrive, Dropbox, Zoho), 3 fluxos automáticos, histórico recente, último par, verificação de integridade (`rclone check`) e auto-recuperação da porta `53682`.
- `src/MainForm.Adobe.cs` — Aba **Adobe** (`AfterFX.exe -r`): detecção do After Effects, extração sob demanda de `hub2ato_host.zip`, ações rápidas e 11 ferramentas `HUB2ATO` integradas.
- `src/MainForm.Dev.cs` — Aba **Dev** 100% nativa: Port Killer `localhost`, Inspetor Offline (`JSON`, `JWT`, `Base64`, `UUID`, `SHA-256/MD5`) e Limpeza Dev (`node_modules`, `.next`, `.venv`, `dist`, `bin/obj`).
- `assets/` — `Urbanist-Black.ttf`, `SegundoAto_Negativo.svg`, `segundoato.ico` e `hub2ato_host.zip` (todos embutidos via `/resource:` pelo `build.ps1`).
- `build.ps1` — Gera o `.ico` e compila `src\*.cs` em `dist\Segundo Ato Hub.exe`.
- `.github/workflows/release.yml` — Workflow automático que compila o `.exe` em `windows-latest` e publica a GitHub Release a cada tag `v*`.
- `VERSION` — Versão atual SemVer (`4.1.0`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos; define apenas `PYTHONIOENCODING=utf-8` nos subprocessos.
- Preferências locais em `<AppDataDir>\config.txt`, histórico do Drive em `<AppDataDir>\drive_recent.txt`, tokens OAuth em `<AppDataDir>\rclone.conf`, binários sob demanda em `<AppDataDir>\bin\` e scripts Adobe em `<AppDataDir>\adobe\hub2ato\`.

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta C# 6+ (`$"..."`, `?.`, `nameof`, `out var`, expression-bodied members). Mantenha todos os `src\*.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1`.
- **Cancelamento:** Usa `taskkill /PID <pid> /T /F` para encerrar subprocessos sem processos órfãos.
- **Versionamento (SemVer):** Ao alterar o projeto, incrementar `VERSION`, `AppInfo.Version` em `src/Tools.cs` e `AssemblyVersion`/`AssemblyFileVersion` em `src/Program.cs` seguindo `MAJOR.MINOR.PATCH`.
