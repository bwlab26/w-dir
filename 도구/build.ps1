# W-Dir 빌드. 윈도우에 들어 있는 C# 컴파일러만 쓴다. -Test 는 시험 실행기(빌드\W-Dir-시험.exe).
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = if ($Test) { Join-Path $root '빌드\W-Dir-시험.exe' } else { Join-Path $root 'W-Dir.exe' }
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$wpf = 'PresentationCore', 'PresentationFramework', 'WindowsBase' | ForEach-Object { "/r:$fw\WPF\$_.dll" }
$etc = 'System.Xaml', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions', 'System.IO.Compression', 'System.Core', 'System.ServiceProcess' | ForEach-Object { "/r:$fw\$_.dll" }
# 윈도우 클립보드 기록(Win+V)을 읽는 데 쓰는 윈도우 런타임
$etc += 'System.Runtime', 'System.Runtime.InteropServices.WindowsRuntime' | ForEach-Object { "/r:$fw\$_.dll" }
$etc += 'Windows.Foundation', 'Windows.ApplicationModel', 'Windows.Storage' | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\$_.winmd" }
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName
$opt = @('/nologo', '/codepage:65001', '/unsafe+', '/optimize+', '/platform:x64', '/warn:3', '/nowarn:0649,0169,0414,0108', "/win32manifest:$root\src\W-Dir.manifest", "/win32icon:$root\src\W-Dir.ico", "/out:$out")
if ($Test) { $etc += "/r:$fw\System.IO.Compression.FileSystem.dll"; $opt += '/target:exe', '/define:TEST'; $src += Get-ChildItem (Join-Path $root '시험') -Filter *.cs | ForEach-Object FullName } else { $opt += '/target:winexe' }
& "$fw\csc.exe" @opt @wpf @etc @src
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "빌드 완료: $out"
