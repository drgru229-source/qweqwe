param([switch]$Tests)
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
Invoke-GhostCompiler /target:exe /out:Test.exe Test.cs
Copy-Item ..\Single040\GhostInput.exe . -Force
Copy-Item ..\Single040\GhostInput-Keygen.exe . -Force
& .\Test.exe
if($LASTEXITCODE){throw "Integration test failed"}
