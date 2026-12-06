# AGENTS.md — YTDLP_GUI (`Segundo Ato YTDLP Simple`)

## 1. Visão Geral e Stack
- **Propósito:** Interface gráfica minimalista, nativa e portátil para o `yt-dlp` no Windows. Permite escolher a pasta de destino, colar um link, escolher qualquer formato de saída de vídeo/áudio suportado pelo `yt-dlp` (além de listar e selecionar streams específicos do link) e baixar sem digitar flags no terminal.
- **Stack:** C# 5 (.NET Framework 4.x / WinForms), compilado diretamente com o `csc.exe` nativo do Windows (`Zero-Dependency`, sem SDK externo, sem Node/Python em runtime).
- **Dependências de runtime:** Auto-gerenciadas! O `ToolManager` procura `yt-dlp.exe` e `ffmpeg.exe` nesta ordem: `bin\` ao lado do `.exe` → `%LOCALAPPDATA%\YTDlpSimple\bin\` → `PATH` do Windows. Se algum faltar, abre o diálogo de confirmação `DependencyPromptForm` (com aviso de que o motor é o `yt-dlp` e links clicáveis para os repositórios oficiais no GitHub) e baixa/extrai automaticamente após confirmação do usuário.

## 2. Comandos de Build e Execução
- **Compilar executável portátil (`dist/Segundo Ato YTDLP Simple.exe`):**
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File ".\build.ps1"
  ```
- **Executar:**
  ```powershell
  & ".\dist\Segundo Ato YTDLP Simple.exe"
  ```
- **Pré-visualizar o diálogo de confirmação de dependências (mesmo em PCs que já têm `yt-dlp`/`ffmpeg`):**
  ```powershell
  & ".\dist\Segundo Ato YTDLP Simple.exe" --test-setup
  ```
- **Testes / Lint:** Projeto single-file sem suite automatizada; validar compilação sem warnings (`csc.exe`) e smoke test abrindo/fechando o `.exe`.

## 3. Arquitetura e Arquivos
- `src/Program.cs` — Aplicação completa em arquivo único (estética **Segundo Ato**: fundo `#000000`, superfícies `#141414`, acento `#E11D3B`, botões pílula, fonte display **Urbanist Black** embutida + **Poppins**):
  - `SvgPathParser` / `BrandTheme` / `BrandAssets`: Paleta oficial, parser vetorial SVG (`M/L/H/V/C/S/Z`), carregamento em memória de `Urbanist-Black.ttf` e renderização vetorial do logo oficial `SegundoAto_Negativo_Alt.svg`.
  - `BrandHeader` / `PillButton` / `StyledTextBox` / `CleanSelectBox` / `CleanCheckBox` / `CleanProgressBar`: Controles 100% desenhados em GDI+ (sem artefatos Win32); símbolo vermelho do logo oficial gira continuamente em 5s (72°/s) igual ao site e acelera durante downloads.
  - `ToolManager` / `DependencyPromptForm`: Resolução de `yt-dlp.exe`/`ffmpeg.exe`, diálogo transparente na estética Segundo Ato com links oficiais no GitHub (`yt-dlp/yt-dlp` e `yt-dlp/FFmpeg-Builds`) e download/extração assíncrona via `WebClient` + `System.IO.Compression.ZipFile` (TLS 1.2).
  - `MainForm`: Escala DPI (`AutoScaleMode.Dpi`), barra de título escura Windows 11 (`DwmSetWindowAttribute`), seleção de formatos de vídeo/áudio do `yt-dlp`, presets de resolução, carregamento dinâmico de streams (`yt-dlp --no-playlist --dump-single-json --no-warnings`), progresso em tempo real e log colapsável.
  - `NativeFolderDialog`: Diálogo moderno de seleção de pasta via COM (`IFileOpenDialog` + `FOS_PICKFOLDERS`), com fallback para `FolderBrowserDialog`.
- `assets/Urbanist-Black.ttf` — Fonte display oficial do Site Segundo Ato (embutida via `/resource:` no `.exe`).
- `assets/SegundoAto_Negativo_Alt.svg` — Logotipo oficial do header do Site Segundo Ato (embutido via `/resource:` no `.exe` e renderizado vetorialmente com rotação contínua do símbolo vermelho).
- `assets/segundoato.ico` — Ícone multi-resolução (16–256px) gerado automaticamente pelo `build.ps1` com o símbolo oficial `#E11D3B`.
- `build.ps1` — Gera `assets/segundoato.ico` e invoca `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` com `/target:winexe /optimize+ /codepage:65001 /win32icon:` e `/resource:` gerando `dist/Segundo Ato YTDLP Simple.exe`.
- `dist/Segundo Ato YTDLP Simple.exe` — Binário portátil final (~130 KB), pode ser movido livremente para qualquer pasta ou Área de Trabalho.
- `VERSION` — Versão atual SemVer do projeto (`1.3.0`).

## 4. Persistência e Ambiente
- Não utiliza variáveis de ambiente próprias nem segredos.
- Define apenas `PYTHONIOENCODING=utf-8` no subprocesso do `yt-dlp` para preservar acentos no stdout/stderr.
- Preferências locais (última pasta e último formato selecionado) são salvas em:
  `%LOCALAPPDATA%\YTDlpSimple\config.txt`
- Binários baixados automaticamente pelo auto-setup ficam isolados em:
  `%LOCALAPPDATA%\YTDlpSimple\bin\`

## 5. Armadilhas Conhecidas e Versionamento
- **Sintaxe C# 5 obrigatória:** O `csc.exe` do .NET Framework 4.0 não suporta recursos de C# 6+ (interpolação `$"..."`, operador `?.`, `nameof`, `out var`, expression-bodied members). Mantenha `src/Program.cs` estritamente em C# 5.
- **Encoding UTF-8:** Sempre compilar com `/codepage:65001` no `build.ps1` para preservar acentos em sistemas Windows CP1252.
- **Cancelamento de downloads:** O cancelamento encerra a árvore de processos via `taskkill /PID <pid> /T /F` para não deixar `ffmpeg.exe` órfão.
- **Versionamento (SemVer):** Ao alterar o projeto, incrementar `VERSION` e os atributos `AssemblyVersion`/`AssemblyFileVersion` em `src/Program.cs` seguindo `MAJOR.MINOR.PATCH`.
