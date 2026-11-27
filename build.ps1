# 使用 Windows 自带的 .NET Framework 编译器构建，不需要安装 Node 或浏览器运行时。
$ErrorActionPreference = 'Stop'
$projectDirectory = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '需要 Windows 64 位和 .NET Framework 4.8。' }
$outputDirectory = Join-Path $projectDirectory 'dist'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $projectDirectory 'src') -Filter '*.cs' | ForEach-Object FullName
$compilerArguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/utf8output','/codepage:65001',('/out:' + (Join-Path $outputDirectory 'LightCapture.exe')),('/win32manifest:' + (Join-Path $projectDirectory 'app.manifest')),'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll',('/reference:' + (Join-Path $projectDirectory 'lib\ScreenRecorderLib.dll')))
$iconFile = Join-Path $projectDirectory 'assets\app.ico'
if (Test-Path -LiteralPath $iconFile) { $compilerArguments += '/win32icon:' + $iconFile }
& $compiler @compilerArguments @sourceFiles
if ($LASTEXITCODE -ne 0) { throw '编译失败。' }
Copy-Item -Path (Join-Path $projectDirectory 'lib\*.dll') -Destination $outputDirectory -Force
Copy-Item -LiteralPath (Join-Path $projectDirectory 'LightCapture.exe.config') -Destination $outputDirectory -Force
Copy-Item -Path (Join-Path $projectDirectory 'lib\*.txt') -Destination $outputDirectory -Force
foreach ($name in @('使用说明.txt','第三方组件说明.txt','LICENSE.txt')) {
    $path = Join-Path $projectDirectory $name
    if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination $outputDirectory -Force }
}
Write-Output ('构建完成：' + (Join-Path $outputDirectory 'LightCapture.exe'))
