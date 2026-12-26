param([switch]$Tests,[switch]$SeparateStore,[string]$OwnerVault)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sdk = dotnet --list-sdks | Where-Object { $_ -match '^\d+\.' } | Select-Object -Last 1
if (!$sdk) { throw 'Install the .NET 8 SDK or newer.' }
$compiler = Join-Path ($sdk.Split('[')[1].TrimEnd(']')) ($sdk.Split(' ')[0]+'\Roslyn\bincore\csc.dll')
$refs = 'mscorlib','System','System.Core','System.Security','Microsoft.CSharp','System.IO.Compression','System.IO.Compression.FileSystem','System.Xml','System.Xml.Linq','System.Windows.Forms','System.Drawing','System.Management','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Xaml','WPF\System.Windows.Presentation','WPF\UIAutomationTypes','WPF\UIAutomationProvider' | ForEach-Object {
  $f = Join-Path $framework "$_.dll"
  if (!(Test-Path $f)) { $f = Join-Path $framework (Split-Path "$_.dll" -Leaf) }
  "/r:$f"
}
function Invoke-GhostCompiler {
  & dotnet $compiler /nologo /noconfig /nostdlib+ /codepage:65001 /langversion:10 /platform:x64 /optimize+ @refs @args
  if ($LASTEXITCODE) {throw 'Build failed'}
}
Invoke-GhostCompiler /target:exe /define:PROVISION /out:Provision.exe Owner.cs LicenseFormat.cs MachineIdentity.cs
$key = Join-Path $PSScriptRoot '..\GhostOwner\build.snk'
if($OwnerVault){
 $OwnerVault=(Resolve-Path -LiteralPath $OwnerVault).Path
 if(!(Test-Path -LiteralPath .\Issuer.pub)){throw 'Place the matching Issuer.pub in Single040 before using -OwnerVault.'}
 New-Item -ItemType Directory -Force -Path (Split-Path $key) | Out-Null
}
if (Test-Path -LiteralPath $key) { throw 'Check previous build signing file.' }
try {
if($OwnerVault){ & .\Provision.exe $OwnerVault }else{ & .\Provision.exe }
if ($LASTEXITCODE) {throw 'Provision failed'}
$common = @("/keyfile:$key",'/resource:Issuer.pub,Issuer','LicenseFormat.cs','MachineIdentity.cs','AccessUI.cs','/resource:Ghost.ico,Ghost')
$src = 'Tools.cs','WinTweaks.cs' ,'TimerMode.cs','GpuEngines.cs','Bundle.cs','Dashboard.cs','InputSwitches.cs','Power.cs','Nvidia.cs','Splash.cs','/resource:Sealed\Plans,Plans','/resource:Sealed\Names,Names','Core.cs','Motion.cs','Policy.cs','Home.cs','Hardware.cs','Network.cs','Gaming.cs','/resource:Sealed\Native,Native','RegistryTools.cs','Window.cs','Pages.cs','/resource:Sealed\Gaming,Gaming','/resource:Sealed\Catalog,Catalog','ClientLicense.cs'
foreach($file in 'NVCleanstall_1.19.0.exe','RealtekNetadaptercx.exe','intPolicy_x64.exe','nvidiaProfileInspector.exe') { $src += "/resource:Assets\$file,$file" }
$src += '/resource:Sealed\Ghost Precision.nip,Ghost Precision.nip'
$src += "/r:$framework\System.Web.Extensions.dll"
$src += "/r:$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Management.Automation\v4.0_3.0.0.0__31bf3856ad364e35\System.Management.Automation.dll"
foreach($file in 'DeviceCleanup.exe','TCPOptimizer.exe','DDU.zip'){ $src += "/resource:Assets\$file,$file" }
if($SeparateStore){ $src += '/define:SEPARATE_STORE' }
foreach($file in Get-ChildItem Assets\WinUtil -File){
 if($file.Extension -ne '.json'){ $src += "/resource:$($file.FullName),WU.$($file.Name)" }
}
foreach($file in 'WU.tweaks.json','WU.dns.json','private net settings2.spg'){ $src += "/resource:Sealed\$file,$file" }
Invoke-GhostCompiler /target:winexe /define:ISSUER /out:GhostInput-Keygen.exe /win32manifest:app.manifest /win32icon:Ghost.ico '/resource:Owner.bind,Location' @common Owner.cs
Invoke-GhostCompiler /target:winexe /out:GhostInput.exe /win32manifest:app.manifest /win32icon:Ghost.ico @common @src
if ($Tests) {
  Invoke-GhostCompiler /target:exe /main:Ghost.Tests /out:Tests.exe Tests.cs Owner.cs '/resource:Owner.bind,Location' @common @src
  & .\Tests.exe
  if ($LASTEXITCODE) { throw 'Tests failed' }
}
}finally{
 if(Test-Path -LiteralPath $key){Remove-Item -LiteralPath $key}
 if(Test-Path -LiteralPath .\Owner.bind){Remove-Item -LiteralPath .\Owner.bind}
 if(Test-Path -LiteralPath .\Provision.exe){Remove-Item -LiteralPath .\Provision.exe}
}
