# DOUBAO-ORIGIN · build script · 上游 Iris-change/spider-codex (MIT)
# 如果同目录有 Spider-Codex.ico 就带上图标，没有也能编译（图标不随本仓库分发）
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('PresentationCore.dll','PresentationFramework.dll','WindowsBase.dll') | ForEach-Object { '/reference:' + (Join-Path $framework ('WPF\' + $_)) }
$cscArgs = @(
  '/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
  '/reference:System.Xaml.dll','/reference:System.Web.Extensions.dll',
  '/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll'
) + $refs
$icon = Join-Path $PSScriptRoot 'Spider-Codex.ico'
if (Test-Path -LiteralPath $icon) { $cscArgs += ('/win32icon:' + $icon) }
$cscArgs += ('/out:' + (Join-Path $PSScriptRoot 'Spider-Shortcut.exe'))
$cscArgs += (Join-Path $PSScriptRoot 'ShortcutLauncher.cs')
& (Join-Path $framework 'csc.exe') @cscArgs
if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed' }