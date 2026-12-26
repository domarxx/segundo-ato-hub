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

- **Teste de interface após o build** (Windows PowerShell, preferências temporárias): `powershell -NoProfile -STA -ExecutionPolicy Bypass -File ".\tests\ui.ps1"`. Opcional: `-Screenshots <pasta existente>`.

## 3. Arquitetura e Arquivos
- `src/Brand.cs` — `BrandTheme` (paleta `/crm`: `#050507`, glass translúcido, `#E11D3B`), `CrmBackdropRenderer`, `MotionEase`, `SvgPathParser` e `BrandAssets` (`Urbanist-Black.ttf` + `Segoe UI` + logo `SegundoAto_Negativo.svg`).
- `src/Controls*.cs` — GDI/GDI+: campos, painéis e timeline em `Controls.cs`, cabeçalho e abas em `.Navigation`, botões e interação de teclado em `.Buttons`.
- `src/AppInfo.cs` e `Jobs.cs` — Metadados, verificação de atualização, modelos e opções. `Tools.cs` — resolução de pacotes, caminhos e modo portátil; `Tools.Cloud`, `.Download` e `.Media` agrupam operações de cada domínio.
- `src/Dialogs.cs` — `BrandedDialogForm` e prompts. `SettingsForm.cs` — pacotes, desinstalação local/WinGet e visibilidade das abas.
- `src/Program.cs` — entrada e versão do assembly. `MainForm.cs` — janela e layout compartilhado. `MainForm.Navigation.cs` registra as seis áreas, títulos, dicas, atalhos e visibilidade. `MainForm.Drop.cs` roteia arquivos arrastados.
- `MainForm.Preferences`, `.Tasks`, `.Dependencies` e `.Updates` — preferências, processos/cancelamento, instalação sob demanda e atualização do Hub. As parciais de cada aba controlam seu estado ocupado.
- Submódulos: `MainForm.Download.*` (avançado, execução, atualização de ferramentas), `MainForm.Convert.*` (execução, FFmpeg, imagens) e `MainForm.Drive.*` (conexão, histórico, transferência).
- `src/MainForm.Download.cs` — Aba **Baixar** com 3 chips (`Vídeo / Áudio` via `yt-dlp`, `Imagens / Galerias` via `gallery-dl`, `Arquivo / Torrent` via `aria2c`), detecção automática de `magnet:?`/`.torrent`/`.zip`/`.iso`, painel Avançado recolhível e timeline visual.
- `src/MainForm.Convert.cs` — Aba **Mídia** sensível ao contexto (filtra formatos por tipo `video`/`audio`/`image`/`cbz`), inspeção `ffprobe` automática no cabeçalho de Origem, prévia viva no Destino, corte automático de silêncio (`FFmpeg`), Upscale IA 2x/4x (`Real-ESRGAN`) e roteamento inteligente de Drag & Drop (`.pdf`/compactados → `Arquivos`, pastas → `Drive`, mídia → `Mídia`).
- `src/MainForm.Files.cs` — Aba **Arquivos** com chips táteis (sem dropdowns): **Compactar / Extrair** (`7-Zip CLI` `.zip`, `.7z`, `.rar`, `.tar.gz`, `.iso` + senha opcional) e **Ferramentas PDF** (`pdfcpu` comprimir, juntar, dividir e extrair páginas).
- `src/MainForm.Drive.cs` — Aba **Drive** (`rclone` multi-nuvem: Google Drive, OneDrive, Dropbox, Zoho), 3 fluxos automáticos, histórico recente, último par, verificação de integridade (`rclone check`) e auto-recuperação da porta `53682`.
- `src/MainForm.Adobe.cs` — Aba **Adobe** (Gerenciador de Extensão CEP): detecção do After Effects, instalação/atualização/desinstalação de pacotes `.zxp`/`.zip` em `%APPDATA%\Adobe\CEP\extensions`, ativação de `PlayerDebugMode=1` (`HKCU`), atalho para pasta CEP e abertura do After Effects.
- `src/MainForm.Dev.cs` — Aba **Dev** 100% nativa: Port Killer `localhost`, Inspetor Offline (`JSON`, `JWT`, `Base64`, `UUID`, `SHA-256/MD5`) e Limpeza Dev (`node_modules`, `.next`, `.venv`, `dist`, `bin/obj`).
- `assets/` — `Urbanist-Black.ttf`, `SegundoAto_Negativo.svg`, `segundoato.ico` e `hub2ato_host.zip` (todos embutidos via `/resource:` pelo `build.ps1`).
- `build.ps1` — Gera o `.ico` e compila `src\*.cs` em `dist\Segundo Ato Hub.exe`.
- `.github/workflows/release.yml` — Workflow automático que compila o `.exe` em `windows-latest` e publica a GitHub Release a cada tag `v*`.
- `VERSION` — Versão atual SemVer (`5.0.2`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos; define apenas `PYTHONIOENCODING=utf-8` nos subprocessos.
- Preferências locais em `<AppDataDir>\config.txt`, histórico do Drive em `<AppDataDir>\drive_recent.txt`, tokens OAuth em `<AppDataDir>\rclone.conf`, binários sob demanda em `<AppDataDir>\bin\` e scripts Adobe em `<AppDataDir>\adobe\hub2ato\`.

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta C# 6+ (`$"..."`, `?.`, `nameof`, `out var`, expression-bodied members). Mantenha todos os `src\*.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1`.
- **Cancelamento:** Usa `taskkill /PID <pid> /T /F` para encerrar subprocessos sem processos órfãos.
- **Versionamento (SemVer):** Atualizar `VERSION` e `AppInfo.Version` em `src/AppInfo.cs` juntos (`MAJOR.MINOR.PATCH`). `build.ps1` valida a correspondência; `src/Program.cs` deriva as duas versões do assembly da constante.
