param([string]$Screenshots)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$exe = (Resolve-Path "$PSScriptRoot\..\dist\Segundo Ato Hub.exe").Path
$asm = [Reflection.Assembly]::LoadFrom($exe)
$compiler = New-Object Microsoft.CSharp.CSharpCodeProvider
$options = New-Object CodeDom.Compiler.CompilerParameters
$options.GenerateInMemory = $true
$options.ReferencedAssemblies.AddRange([string[]]@($exe, 'System.dll','System.Windows.Forms.dll','System.Drawing.dll'))
$source = @'
public class PreviewHub : YtDlpSimple.MainForm {
    protected override void OnShown(System.EventArgs e) { }
    public void Key(System.Windows.Forms.Keys key) {
        var m = new System.Windows.Forms.Message();
        ProcessCmdKey(ref m, key);
    }
}
'@
$result = $compiler.CompileAssemblyFromSource($options, $source)
if ($result.Errors.HasErrors) { throw ($result.Errors | Out-String) }
$temp = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
$type = $asm.GetType('YtDlpSimple.MainForm')
function Field($name) { return ,$type.GetField($name, 'NonPublic,Instance').GetValue($form) }
function Call($name, $values = @()) {
    $method = $type.GetMethod($name, [Reflection.BindingFlags]'NonPublic,Instance')
    $params = $method.GetParameters()
    for ($i=0; $i -lt $params.Length; $i++) {
        if ($params[$i].ParameterType.IsEnum) {
            $values[$i] = [Enum]::Parse($params[$i].ParameterType, $values[$i])
        }
    }
    $method.Invoke($form, $values)
}
function Check($condition, $message) { if (!$condition) { throw $message } }
function Capture($name) {
    [Windows.Forms.Application]::DoEvents()
    $card = Field '_mainCard'
    Check (@($card.Controls | Where-Object Visible).Count -eq 1) "Active panels: $name"
    Check ($card.Bottom -lt (Field '_lblStatus').Top) "Footer overlap: $name"
    Check (!$card.HorizontalScroll.Visible) "Horizontal overflow: $name"
    Write-Host "$name $($form.Size) $((Field '_lblTabTitle').Text)"
    if (!$Screenshots) { return }
    $bmp = New-Object Drawing.Bitmap $form.Width,$form.Height
    try {
        $form.DrawToBitmap($bmp, $form.ClientRectangle)
        $bmp.Save((Join-Path $Screenshots "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally { $bmp.Dispose() }
}
try {
    [Windows.Forms.Application]::EnableVisualStyles()
    $asm.GetType('YtDlpSimple.ToolManager').GetField('_resolvedAppDataDir','NonPublic,Static').SetValue($null, $temp.FullName)
    Set-Content "$temp\config.txt" 'hidden_tabs='
    $asm.GetType('YtDlpSimple.BrandAssets').GetMethod('Init').Invoke($null,$null)
    $form = $result.CompiledAssembly.CreateInstance('PreviewHub')
    $form.ShowInTaskbar = $false
    $form.StartPosition = 'Manual'
    $form.Location = New-Object Drawing.Point -5000,0
    $form.Show()
    (Field '_txtFolder').Text = 'C:\Downloads'
    Capture download
    Check (!(Field '_lblTabHint').Visible) 'Guide collapsed at startup'
    (Field '_btnGuide').GetType().GetMethod('OnClick',[Reflection.BindingFlags]'NonPublic,Instance').Invoke((Field '_btnGuide'),@([EventArgs]::Empty))
    Check ((Field '_lblTabHint').Visible) 'Open guide'
    Capture guide
    $form.Key('F1')
    Check (!(Field '_lblTabHint').Visible) 'Hide guide'
    Call ToggleAdvancedPanel
    Capture advanced
    Call SelectDownloadMode @('Images')
    (Field '_btnToggleBatch').GetType().GetMethod('OnClick',[Reflection.BindingFlags]'NonPublic,Instance').Invoke((Field '_btnToggleBatch'),@([EventArgs]::Empty))
    Call BeginBusyState @('TEST',$true,$true)
    Check (!(Field '_segmentedTabs').Enabled) 'Navigation while busy'
    Call EndBusyState
    Check ((Field '_btnDownload').Text -like '*IMAGENS') 'Lost batch mode'
    Check (!(Field '_videoOptions').Visible) 'Video controls in gallery'
    Capture images
    Call SelectDownloadMode @('DirectTorrent')
    Check (!(Field '_cmbCookies').Visible) 'Cookies in direct mode'
    Capture direct
    $form.Key('F1')
    $form.Key('Control,Tab')
    Check (!(Field '_lblTabHint').Visible) 'Guide collapsed after switching tabs'
    Check ((Field '_panelConvert').Visible) 'Ctrl+Tab'
    Capture media
    Call PopulateConvertFormatsForKind @('image')
    Check (!(Field '_convTrimSlider').Visible) 'Image timeline'
    Check (!(Field '_btnConvFps').Visible) 'Image FPS'
    Capture convertImage
    Call PopulateConvertFormatsForKind @('audio')
    Check ((Field '_convTrimSlider').Visible) 'Audio timeline'
    Check (!(Field '_cmbConvRes').Visible) 'Audio resolution'
    Capture convertAudio
    Call PopulateConvertFormatsForKind @('video')
    Check ((Field '_btnConvFps').Visible -and (Field '_cmbConvRes').Visible) 'Video controls'
    Call PopulateConvertFormatsForKind @('audio')
    Check (@((Field '_cmbConvFormat').Items | Group-Object Key | Where-Object Count -gt 1).Count -eq 0) 'Duplicate audio formats'
    $form.Key('Control,D3')
    Capture files
    Call SelectFilesMode @('Pdf')
    Call SelectPdfAction @('trim')
    Check ((Field '_txtPdfPages').Visible) 'Missing page selection'
    Capture pdf
    Call SelectPdfAction @('merge')
    Check (!(Field '_txtPdfPages').Visible) 'Pages in merge mode'
    Capture merge
    foreach ($tab in 'Drive','Adobe','Dev') {
        if ($tab -eq 'Dev') { Call SelectDevMode @('Inspector') }
        Call SwitchTab @($tab)
        Capture $tab
    }
    $form.Key('Control,L')
    Check ((Field '_txtLog').Visible) 'Details'
    (Field '_hiddenTabKeys').Add('dev')
    Call RebuildVisibleTabs
    Check ((Field '_panelDownload').Visible) 'Fallback tab'
    Check ((Field '_segmentedTabs').TabStop -and (Field '_segmentedTabs').AccessibleRole -eq 'PageTabList') 'Tabs keyboard accessibility'
    Check ((Field '_cmbConvFormat').AccessibleRole -eq 'ComboBox') 'Select accessible role'
    Check ((Field '_btnAppUpdate').ButtonStyle.ToString() -eq 'Secondary') 'Single Accent CTA per screen'
    $confirmType = $asm.GetType('YtDlpSimple.ConfirmActionForm')
    $confirmDlg = [Activator]::CreateInstance($confirmType, @('Teste','TESTE','Resumo?','Detalhe','APAGAR','Cancelar'))
    try {
        $safeBtn = $confirmType.GetField('_btnSafe', 'NonPublic,Instance').GetValue($confirmDlg)
        Check ($safeBtn.TabIndex -eq 0 -and $safeBtn.ButtonStyle.ToString() -eq 'Secondary') 'Safe action first in destructive confirm'
    } finally { $confirmDlg.Dispose() }
} finally {
    if ($form) { $form.Dispose() }
    Remove-Item $temp.FullName -Recurse -Force
}
