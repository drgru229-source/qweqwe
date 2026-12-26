# Host for the embedded MIT-licensed WinUtil tweak definitions.
param($catalog,$dns,$ids,[bool]$undo,[bool]$preview,$choice)
$sync = @{ configs = @{ tweaks = ConvertFrom-Json -InputObject $catalog; dns = ConvertFrom-Json -InputObject $dns } }
$global:WinUtilJobErrorCount = 0
$issues = New-Object 'System.Collections.Generic.List[string]'
function Write-WinUtilLog {
 param($Level,$Component,$Message)
 if($Level -eq 'ERROR'){
  $global:WinUtilJobErrorCount++
  $issues.Add("$Component - $Message")
 }
}
function Invoke-WPFRunspace { param($ScriptBlock) & $ScriptBlock }
$global:refreshShell = $false
$global:restartShell = $false
function Invoke-WinUtilExplorerUpdate {
 param($action)
 if($action -eq 'restart'){$global:restartShell=$true}else{$global:refreshShell=$true}
}
$cfg=$sync.configs.tweaks
$cfg.WPFToggleDarkMode.InvokeScript=@('Invoke-WinUtilExplorerUpdate')
$cfg.WPFToggleDarkMode.UndoScript=@('Invoke-WinUtilExplorerUpdate')
$cfg.WPFTweaksTelemetry.InvokeScript=@({[Environment]::SetEnvironmentVariable('POWERSHELL_TELEMETRY_OPTOUT','1','Machine')}.ToString())
$cfg.WPFTweaksTelemetry.UndoScript=@({[Environment]::SetEnvironmentVariable('POWERSHELL_TELEMETRY_OPTOUT',$null,'Machine')}.ToString())
$cfg.WPFTweaksDiskCleanup.InvokeScript=@({
 $clean=Start-Process "$env:SystemRoot\System32\cleanmgr.exe" -ArgumentList "/d $env:SystemDrive /VERYLOWDISK" -Wait -PassThru
 if($clean.ExitCode){throw "cleanmgr $($clean.ExitCode)"}
 & "$env:SystemRoot\System32\dism.exe" /Online /Cleanup-Image /StartComponentCleanup /ResetBase
 if($LASTEXITCODE -notin 0,3010){throw "DISM $LASTEXITCODE"}
}.ToString())
$cfg.WPFTweaksDeleteTempFiles.InvokeScript=@({
 # Remove leaf items without following junctions. Keep active GhostInput bundles.
 function Clear-WinUtilTempFolder([string]$path){
  $dir=Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
  if(!$dir -or !$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){return}
  foreach($entry in (Get-ChildItem -LiteralPath $path -Force -ErrorAction SilentlyContinue)){
   if(($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $entry.Name -like 'remoteIpMoProxy_*' -or $entry.Name -like 'GhostInput-*'){continue}
   if($entry.PSIsContainer){
    Clear-WinUtilTempFolder $entry.FullName
    try{[IO.Directory]::Delete($entry.FullName,$false)}catch{}
   }else{Remove-Item -LiteralPath $entry.FullName -Force -ErrorAction SilentlyContinue}
  }
 }
 Clear-WinUtilTempFolder ([IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'),'Temp'))
 Clear-WinUtilTempFolder "$env:SystemRoot\Temp"
}.ToString())
$cfg.WPFTweaksWidget.InvokeScript=@({
 Get-Process -Name Widgets,WidgetService -ErrorAction SilentlyContinue | Stop-Process -ErrorAction SilentlyContinue
 Get-AppxPackage Microsoft.WidgetsPlatformRuntime -AllUsers | Remove-AppxPackage -AllUsers
 Get-AppxPackage MicrosoftWindows.Client.WebExperience -AllUsers | Remove-AppxPackage -AllUsers
 Invoke-WinUtilExplorerUpdate -action restart
}.ToString())
foreach($key in $ids){
 $item=$cfg.$key
 if(!$item){throw "Unknown WinUtil item $key"}
 if($preview){
  foreach($part in @($item.InvokeScript)+@($item.UndoScript)){if($part){$null=[scriptblock]::Create($part)}}
  Write-Output $key
  continue
 }
 try{
  if($key -eq 'WPFTweaksBlockAdobeNet'){throw 'Documentation only'}
  $global:LASTEXITCODE=0
  if($key -eq 'WPFOOSUbutton'){
    $file=Join-Path $env:TEMP ("GhostInput-"+[guid]::NewGuid()+".exe")
    try{
     Invoke-WebRequest -UseBasicParsing -Uri 'https://dl5.oo-software.com/files/ooshutup10/OOSU10.exe' -OutFile $file -ErrorAction Stop
     $signature=Get-AuthenticodeSignature -LiteralPath $file
     if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O&O Software GmbH'){throw 'O&O signature verification failed'}
     Start-Process -FilePath $file -Wait -ErrorAction Stop
    }finally{if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file -Force}}
    continue
  }
  if($key -eq 'WPFchangedns'){
    if(!(Set-WinUtilDNS -DNSProvider $choice)){throw 'DNS failed'}
    continue
  }
  if($key -eq 'WPFMultiplaneOverlay'){
    foreach($r in $item.registry){
      if($null -eq $r.Values.$choice){throw 'Unknown MPO choice'}
      Set-WinUtilRegistry -Path $r.Path -Name $r.Name -Type $r.Type -Value $r.Values.$choice
    }
    continue
  }
  if($key -in 'WPFAddUltPerf','WPFRemoveUltPerf'){
    $state='HKCU:\Software\GhostInput'
    $saved=(Get-ItemProperty -LiteralPath $state -Name WinUtilPower -ErrorAction SilentlyContinue).WinUtilPower
    if($key -eq 'WPFAddUltPerf'){
     if($saved){throw 'Ultimate Performance already registered'}
     $line=powercfg.exe /duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61
     if($LASTEXITCODE -or $line -notmatch '[a-fA-F0-9-]{36}'){throw 'Power scheme unavailable'}
     $guid=[guid]$Matches[0]
     if(!(Test-Path $state)){New-Item $state|Out-Null}
     Set-ItemProperty -LiteralPath $state -Name WinUtilPower -Value $guid.ToString()
     powercfg.exe /setactive $guid.ToString()
     if($LASTEXITCODE){throw 'Unable to activate power scheme'}
    }else{
     if(!$saved){throw 'No WinUtil power scheme'}
     powercfg.exe /delete ([guid]$saved).ToString()
     if($LASTEXITCODE){throw 'Cannot remove the active power scheme'}
     Remove-ItemProperty -LiteralPath $state -Name WinUtilPower
    }
    continue
  }
  Invoke-WinUtilTweaks -CheckBox $key -undo $undo | Out-Null
  if($LASTEXITCODE -notin 0,3010){$issues.Add("$key - exit $LASTEXITCODE")}
 }catch{$issues.Add("$key - $($_.Exception.Message)")}
}
if($global:restartShell){
 $session=[Diagnostics.Process]::GetCurrentProcess().SessionId
 Get-Process -Name explorer -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session | Stop-Process -Force
 Start-Process "$env:SystemRoot\explorer.exe"
}elseif($global:refreshShell){Update-GhostExplorer -action refresh}
if($issues.Count){throw ($issues -join [Environment]::NewLine)}
