using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private bool TryPrepareDriveJob(bool forVerify, Action retryAction, out RcloneJobOptions job, out string cachedName)
        {
            job = null;
            cachedName = "";

            string srcRaw = _txtDriveUrl.Text.Trim();
            string dstRaw = _txtDriveFolder.Text.Trim();

            CloudProvider srcProv = _selectedCloud;
            string srcSpec = "", srcId = "", srcDispName = "", srcUnsupported = "";
            bool srcIsFile = false;
            bool srcIsLocal = !string.IsNullOrEmpty(srcRaw) && Directory.Exists(srcRaw);
            bool srcIsCloud = !srcIsLocal && ToolManager.TryParseCloudTarget(_selectedCloud, srcRaw, true,
                out srcProv, out srcSpec, out srcId, out srcDispName, out srcIsFile, out srcUnsupported);

            if (!srcIsCloud && !srcIsLocal)
            {
                ShowDriveError(!string.IsNullOrEmpty(srcUnsupported)
                    ? srcUnsupported
                    : ("Informe um link/caminho válido do " + ToolManager.GetCloudDisplayName(_selectedCloud) + " ou escolha uma pasta local na Origem."));
                return false;
            }
            if (forVerify && srcIsFile)
            {
                SetStatus("A verificação de integridade (rclone check) funciona para pastas completas.", true);
                return false;
            }

            CloudProvider dstProv = _selectedCloud;
            string dstSpec = "", dstId = "", dstDispName = "", dstUnsupported = "";
            bool dstIsFile = false;
            bool dstIsCloud = ToolManager.TryParseCloudTarget(_selectedCloud, dstRaw, false,
                out dstProv, out dstSpec, out dstId, out dstDispName, out dstIsFile, out dstUnsupported);

            if (!string.IsNullOrEmpty(dstUnsupported))
            {
                _txtDriveFolder.HasError = true;
                SetStatus(dstUnsupported, true);
                _txtDriveFolder.Inner.Focus();
                return false;
            }

            RcloneTransferMode mode;
            if (srcIsLocal && dstIsCloud)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino na nuvem precisa ser uma pasta (não um arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                mode = RcloneTransferMode.PcToDrive;
            }
            else if (srcIsLocal && !dstIsCloud)
            {
                _txtDriveFolder.HasError = true;
                SetStatus("Para enviar uma pasta local (PC → Nuvem), informe um link de pasta ou prefixo (ex: onedrive:Pasta, zoho:Pasta) no Destino.", true);
                _txtDriveFolder.Inner.Focus();
                return false;
            }
            else if (srcIsCloud && dstIsCloud)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino na nuvem precisa ser uma pasta (não um arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                if (string.Equals(srcSpec, dstSpec, StringComparison.OrdinalIgnoreCase))
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("A pasta de destino precisa ser diferente da pasta de origem.", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                mode = RcloneTransferMode.DriveToDrive;
            }
            else
            {
                if (string.IsNullOrEmpty(dstRaw))
                {
                    SetStatus("Escolha uma pasta de destino no PC ou informe um destino na nuvem.", true);
                    return false;
                }
                if (!forVerify)
                {
                    try { if (!Directory.Exists(dstRaw)) Directory.CreateDirectory(dstRaw); }
                    catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return false; }
                }
                else if (!Directory.Exists(dstRaw))
                {
                    SetStatus("A pasta local de destino ainda não existe para verificar.", true);
                    return false;
                }
                mode = RcloneTransferMode.DriveToPc;
            }

            if (!EnsureToolsReadyOrPrompt(false, false, true, retryAction)) return false;

            if (srcIsCloud && !ToolManager.IsRcloneCloudConnected(srcProv))
            {
                SelectCloudProvider(srcProv, false);
                ConnectCloud(srcProv, retryAction);
                return false;
            }
            if (dstIsCloud && !ToolManager.IsRcloneCloudConnected(dstProv))
            {
                SelectCloudProvider(dstProv, false);
                ConnectCloud(dstProv, retryAction);
                return false;
            }

            bool needsGdriveWrite = !forVerify && dstIsCloud && dstProv == CloudProvider.GoogleDrive;
            if (needsGdriveWrite && ToolManager.IsRcloneDriveReadOnly())
            {
                ToolManager.DisconnectRcloneCloud(CloudProvider.GoogleDrive);
                UpdateDriveAccountUi();
                SetStatus("Reconectando conta Google com permissão para gravar na pasta de destino...", false);
                ConnectCloud(CloudProvider.GoogleDrive, retryAction);
                return false;
            }

            CancelDriveBackgroundProbe();
            SaveConfig();

            string srcLabelForHist = srcIsLocal
                ? GetShortLocalFolderName(srcRaw)
                : (!string.IsNullOrEmpty(_driveOriginName) && string.Equals(_driveOriginRemoteSpec, srcSpec, StringComparison.Ordinal) ? _driveOriginName : srcDispName);
            string dstLabelForHist = dstIsCloud
                ? (!string.IsNullOrEmpty(_driveDestName) && string.Equals(_driveDestRemoteSpec, dstSpec, StringComparison.Ordinal) ? _driveDestName : dstDispName)
                : GetShortLocalFolderName(dstRaw);
            RecordDriveHistory(srcIsCloud, srcProv, srcRaw, srcLabelForHist, dstIsCloud, dstProv, dstRaw, dstLabelForHist);

            job = new RcloneJobOptions();
            job.Mode = mode;
            job.SourceProvider = srcProv;
            job.DestinationProvider = dstProv;
            job.SourceDriveId = srcId;
            job.SourceRemoteSpec = srcSpec;
            job.SourceLocalPath = srcIsLocal ? srcRaw : "";
            job.IsSingleFile = srcIsFile;
            job.DestinationFolder = dstIsCloud ? "" : dstRaw;
            job.DestinationDriveId = dstId;
            job.DestinationRemoteSpec = dstSpec;
            job.Transfers = _driveTransfers;
            job.BwLimit = (mode == RcloneTransferMode.DriveToDrive) ? "" : _txtDriveBwLimit.Text.Trim();

            if (srcIsLocal) cachedName = GetShortLocalFolderName(srcRaw);
            else if (string.Equals(_driveOriginRemoteSpec, srcSpec, StringComparison.Ordinal) && !string.IsNullOrEmpty(_driveOriginName)) cachedName = _driveOriginName;
            else cachedName = srcDispName;
            return true;
        }

        private string ResolveDriveSubfolderName(RcloneJobOptions job, string cachedName, bool keepFolder)
        {
            if (!keepFolder || job.IsSingleFile) return "";
            string rawName = cachedName;
            if (string.IsNullOrEmpty(rawName))
            {
                if (job.Mode == RcloneTransferMode.PcToDrive)
                {
                    rawName = GetShortLocalFolderName(job.SourceLocalPath);
                }
                else if (job.SourceProvider == CloudProvider.GoogleDrive)
                {
                    rawName = ToolManager.FetchGoogleDriveItemName(job.SourceDriveId);
                }
            }
            string safe = ToolManager.SanitizeFolderName(rawName);
            if (string.IsNullOrEmpty(safe) && !string.IsNullOrEmpty(job.SourceDriveId))
            {
                safe = ToolManager.GetCloudShortName(job.SourceProvider) + "_" + job.SourceDriveId.Substring(0, Math.Min(8, job.SourceDriveId.Length));
            }
            return safe;
        }

        private void StartDriveDownload()
        {
            if (_isBusy) return;
            RcloneJobOptions job;
            string cachedName;
            if (!TryPrepareDriveJob(false, delegate { StartDriveDownload(); }, out job, out cachedName)) return;

            bool keepFolder = _driveKeepFolder;
            string rcloneExe = ToolManager.GetRclonePath();
            string badgeText = (job.Mode == RcloneTransferMode.PcToDrive) ? "ENVIANDO" : "COPIANDO";
            string srcCloudName = ToolManager.GetCloudDisplayName(job.SourceProvider);
            string dstCloudName = ToolManager.GetCloudDisplayName(job.DestinationProvider);

            BeginBusyState(badgeText, true, true);
            SetStatus(job.Mode == RcloneTransferMode.DriveToDrive
                ? ("Preparando cópia entre nuvens (" + ToolManager.GetCloudShortName(job.SourceProvider) + " → " + ToolManager.GetCloudShortName(job.DestinationProvider) + ")...")
                : (job.Mode == RcloneTransferMode.PcToDrive
                    ? ("Preparando envio da pasta para " + dstCloudName + "...")
                    : (job.IsSingleFile ? ("Copiando arquivo do " + srcCloudName + "...") : ("Preparando cópia da pasta do " + srcCloudName + "..."))), false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                if (!job.IsSingleFile && keepFolder && !_cancelRequested)
                {
                    job.SubfolderName = ResolveDriveSubfolderName(job, cachedName, true);
                    if (!string.IsNullOrEmpty(job.SubfolderName))
                    {
                        RunOnUi(delegate
                        {
                            string verb = (job.Mode == RcloneTransferMode.PcToDrive) ? "Enviando" : "Copiando";
                            SetStatus(verb + " pasta \"" + job.SubfolderName + "\"...", false);
                        });
                    }
                }

                string args = ToolManager.BuildRcloneCopyArgs(job);
                RunOnUi(delegate { AppendLog("> rclone " + args); });

                int exitCode = -1;
                string lastError = "";
                List<string> failedItems = new List<string>();
                Regex rxCopyErr = new Regex(@"ERROR\s*:\s*(.+?):\s*(.+)$", RegexOptions.IgnoreCase);
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { HandleRcloneLine(line); },
                        delegate(string line)
                        {
                            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                lastError = line.Trim();
                                Match mErr = rxCopyErr.Match(line);
                                if (mErr.Success)
                                {
                                    string item = mErr.Groups[1].Value.Trim();
                                    string reason = mErr.Groups[2].Value.Trim();
                                    string entry = item + " — " + reason;
                                    if (!failedItems.Contains(entry)) failedItems.Add(entry);
                                }
                            }
                            HandleRcloneLine(line);
                        });
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PAUSADO", BrandTheme.MutedForeground);
                        AppendLog("⏸ Interrompido após " + elapsedStr + ".");
                        SetStatus("Transferência interrompida após " + elapsedStr + ". Clique novamente para retomar.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(job.Mode == RcloneTransferMode.PcToDrive
                            ? ("Envio para " + dstCloudName + " concluído em " + elapsedStr + "!")
                            : ("Cópia do " + srcCloudName + " concluída em " + elapsedStr + "!"), false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        if (failedItems.Count > 0)
                        {
                            AppendLog("");
                            AppendLog(string.Format("--- RESUMO DOS ERROS ({0} {1} · {2}) ---",
                                failedItems.Count, failedItems.Count == 1 ? "arquivo" : "arquivos", elapsedStr));
                            foreach (string f in failedItems) AppendLog("  ✕ " + f);
                        }
                        else
                        {
                            AppendLog("✕ Encerrado com erro após " + elapsedStr + ".");
                        }
                        SetStatus(TranslateRcloneError(lastError, job.Mode == RcloneTransferMode.PcToDrive ? dstCloudName : srcCloudName, failedItems.Count), true);
                    }
                });
            });
        }

        private void StartDriveVerify()
        {
            if (_isBusy) return;
            RcloneJobOptions job;
            string cachedName;
            if (!TryPrepareDriveJob(true, delegate { StartDriveVerify(); }, out job, out cachedName)) return;

            bool keepFolder = _driveKeepFolder;
            string rcloneExe = ToolManager.GetRclonePath();

            BeginBusyState("VERIFICANDO", true, true);
            SetStatus("Verificando integridade (MD5 e tamanho) entre origem e destino...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                if (keepFolder && !_cancelRequested)
                {
                    job.SubfolderName = ResolveDriveSubfolderName(job, cachedName, true);
                }

                string args = ToolManager.BuildRcloneCheckArgs(job);
                RunOnUi(delegate { AppendLog("> rclone " + args); });

                int exitCode = -1;
                int matchingFiles = 0;
                List<string> missingFiles = new List<string>();
                List<string> differFiles = new List<string>();
                string lastError = "";
                Regex rxMatching = new Regex(@"(\d+)\s+matching files", RegexOptions.IgnoreCase);
                Regex rxMissing = new Regex(@"ERROR\s*:\s*(.+?):\s*file not in\b", RegexOptions.IgnoreCase);
                Regex rxDiffer = new Regex(@"ERROR\s*:\s*(.+?):\s*(sizes differ|md5 differ|hashes differ|corrupted)", RegexOptions.IgnoreCase);

                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                        delegate(string line)
                        {
                            Match mm = rxMatching.Match(line);
                            if (mm.Success)
                            {
                                int n;
                                if (int.TryParse(mm.Groups[1].Value, out n)) matchingFiles = n;
                            }
                            Match mMiss = rxMissing.Match(line);
                            if (mMiss.Success)
                            {
                                missingFiles.Add(mMiss.Groups[1].Value.Trim());
                            }
                            else
                            {
                                Match mDiff = rxDiffer.Match(line);
                                if (mDiff.Success) differFiles.Add(mDiff.Groups[1].Value.Trim());
                            }
                            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0) lastError = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Verificação de integridade cancelada após " + elapsedStr + ".", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        string okMsg = matchingFiles > 0
                            ? string.Format("Tudo certo! Todos os {0} arquivos conferem 100% ({1}).", matchingFiles, elapsedStr)
                            : ("Tudo certo! Origem e destino conferem 100% (" + elapsedStr + ").");
                        AppendLog("");
                        AppendLog("--- RESUMO DA VERIFICAÇÃO ---");
                        AppendLog("✓ " + okMsg);
                        SetStatus(okMsg, false);
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("AVISO", BrandTheme.Accent);

                        int totalIssues = missingFiles.Count + differFiles.Count;
                        if (totalIssues > 0)
                        {
                            AppendLog("");
                            AppendLog("--- RESUMO DA VERIFICAÇÃO (" + elapsedStr + ") ---");
                            AppendLog(string.Format("✓ Arquivos já corretos: {0}", matchingFiles));
                            if (missingFiles.Count > 0)
                            {
                                AppendLog(string.Format("✕ Faltando no destino ({0}):", missingFiles.Count));
                                foreach (string f in missingFiles) AppendLog("  • " + f);
                            }
                            if (differFiles.Count > 0)
                            {
                                AppendLog(string.Format("⚠ Diferentes ou incompletos ({0}):", differFiles.Count));
                                foreach (string f in differFiles) AppendLog("  • " + f);
                            }
                            AppendLog("Dica: clique no botão principal para copiar apenas o que faltou ou corrigir divergências.");

                            string statusSummary = BuildHumanVerifySummary(matchingFiles, missingFiles, differFiles);
                            SetStatus(statusSummary, true);
                        }
                        else
                        {
                            string cloudLabel = ToolManager.GetCloudDisplayName(job.Mode == RcloneTransferMode.PcToDrive ? job.DestinationProvider : job.SourceProvider);
                            SetStatus(TranslateRcloneError(lastError, cloudLabel, 0), true);
                        }
                    }
                });
            });
        }

        private static string BuildHumanVerifySummary(int matching, List<string> missing, List<string> differ)
        {
            string okPart = matching > 0 ? string.Format("{0} OK · ", matching) : "";
            if (missing.Count == 1 && differ.Count == 0)
            {
                string shortName = Path.GetFileName(missing[0].Replace('/', '\\'));
                if (shortName.Length > 34) shortName = shortName.Substring(0, 31) + "...";
                return string.Format("{0}falta 1 arquivo (\"{1}\"). Clique em Copiar para completar.", okPart, shortName);
            }
            if (missing.Count > 1 && differ.Count == 0)
            {
                return string.Format("{0}faltam {1} arquivos (veja nos detalhes). Clique em Copiar para completar.", okPart, missing.Count);
            }
            if (missing.Count == 0 && differ.Count == 1)
            {
                string shortName = Path.GetFileName(differ[0].Replace('/', '\\'));
                if (shortName.Length > 34) shortName = shortName.Substring(0, 31) + "...";
                return string.Format("{0}1 arquivo diferente/incompleto (\"{1}\"). Clique em Copiar para corrigir.", okPart, shortName);
            }
            return string.Format("{0}{1} faltando e {2} diferentes (veja a lista nos detalhes).", okPart, missing.Count, differ.Count);
        }

        private static string TranslateRcloneError(string rawErr, string cloudName, int failedCount)
        {
            string cloud = string.IsNullOrEmpty(cloudName) ? "a nuvem" : cloudName;
            if (string.IsNullOrWhiteSpace(rawErr))
            {
                return "Ocorreu um erro na operação com " + cloud + ". Consulte os detalhes.";
            }
            string low = rawErr.ToLowerInvariant();
            if (low.IndexOf("cannotcopyfile") >= 0 || low.IndexOf("cannot be copied by the user") >= 0)
            {
                if (failedCount > 0)
                {
                    return string.Format("O dono bloqueou a cópia de {0} {1} no {2} (403). Veja a lista nos detalhes.",
                        failedCount, failedCount == 1 ? "arquivo" : "arquivos", cloud);
                }
                return "O dono bloqueou a cópia/download desses arquivos no " + cloud + " (403 cannotCopyFile). Veja nos detalhes.";
            }
            if (low.IndexOf("ratelimitexceeded") >= 0 || low.IndexOf("userratelimitexceeded") >= 0 || low.IndexOf("429") >= 0 || low.IndexOf("f7008") >= 0)
            {
                return cloud + " limitou a velocidade temporariamente. Reduza Conexões para 2x e tente de novo.";
            }
            if (low.IndexOf("storagequotaexceeded") >= 0 || low.IndexOf("quota") >= 0)
            {
                return "Sem espaço suficiente na sua conta " + cloud + " de destino.";
            }
            if (low.IndexOf("invalid_grant") >= 0 || low.IndexOf("token expired") >= 0 || low.IndexOf("couldn't fetch token") >= 0)
            {
                return "Sua conexão com " + cloud + " expirou. Clique em 'Trocar conta' para reconectar.";
            }
            if (low.IndexOf("not found") >= 0 || low.IndexOf("404") >= 0 || low.IndexOf("directory not found") >= 0)
            {
                return "Pasta não encontrada ou sem acesso em " + cloud + ". Confira o link/caminho e a opção 'No destino'.";
            }
            if (low.IndexOf("403") >= 0 || low.IndexOf("forbidden") >= 0 || low.IndexOf("permission") >= 0)
            {
                return "Sem permissão para ler ou gravar nessa pasta em " + cloud + ".";
            }
            return "Erro na operação com " + cloud + ". Consulte os detalhes.";
        }
    }
}
