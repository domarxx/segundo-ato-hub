using System;
using System.IO;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void OnFormDragEnter(object sender, DragEventArgs e)
        {
            if (!_isBusy && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnFormDragDrop(object sender, DragEventArgs e)
        {
            if (_isBusy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            // If user is already on Arquivos tab, add dropped files/folders there directly
            if (_activeTab == ActiveTab.Files)
            {
                int addedFilesTab = 0;
                foreach (string path in dropped)
                {
                    if ((File.Exists(path) || Directory.Exists(path)) && !_filesInputList.Contains(path))
                    {
                        _filesInputList.Add(path);
                        addedFilesTab++;
                    }
                }
                if (addedFilesTab > 0)
                {
                    AutoAdjustFilesModeFromInputs();
                    UpdateFilesInputSummary();
                    SetStatus(addedFilesTab == 1 ? "Item carregado em Arquivos." : (addedFilesTab + " itens carregados em Arquivos."), false);
                }
                return;
            }

            // Dropping a local folder sends it straight to the Drive tab (PC -> Drive upload)
            if (dropped.Length == 1 && Directory.Exists(dropped[0]))
            {
                SwitchTab(ActiveTab.Drive);
                _txtDriveUrl.Text = dropped[0];
                SetStatus("Pasta local carregada na Origem. Cole o link de destino do Drive para enviar.", false);
                return;
            }

            // Smart routing: PDFs and archives (.zip, .7z, .rar, .tar.gz, .iso) go straight to Arquivos
            bool allPdf = true;
            bool anyArchive = false;
            int validFiles = 0;
            foreach (string path in dropped)
            {
                if (!File.Exists(path)) continue;
                validFiles++;
                string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
                if (ext != ".pdf") allPdf = false;
                if (ToolManager.IsArchiveFile(path)) anyArchive = true;
            }
            if (validFiles > 0 && (allPdf || anyArchive))
            {
                int addedFiles = 0;
                foreach (string path in dropped)
                {
                    if (File.Exists(path) && !_filesInputList.Contains(path))
                    {
                        _filesInputList.Add(path);
                        addedFiles++;
                    }
                }
                if (addedFiles > 0)
                {
                    SwitchTab(ActiveTab.Files);
                    AutoAdjustFilesModeFromInputs();
                    UpdateFilesInputSummary();
                    SetStatus(allPdf
                        ? (addedFiles == 1 ? "PDF carregado em Arquivos." : (addedFiles + " PDFs carregados em Arquivos."))
                        : (addedFiles == 1 ? "Arquivo compactado carregado em Arquivos." : (addedFiles + " arquivos carregados em Arquivos.")), false);
                }
                return;
            }

            int added = 0;
            foreach (string path in dropped)
            {
                if (File.Exists(path) && !_convInputFiles.Contains(path))
                {
                    _convInputFiles.Add(path);
                    added++;
                }
            }
            if (added > 0)
            {
                SwitchTab(ActiveTab.Convert);
                UpdateConvertFilesSummary();
                SetStatus(added == 1 ? "Arquivo carregado em Mídia." : (added + " arquivos carregados em Mídia."), false);
            }
        }
    }
}
