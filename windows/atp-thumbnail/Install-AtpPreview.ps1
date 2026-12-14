$ErrorActionPreference = "Stop"

$providerClsid = "{A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61}"
$thumbnailIid = "{E357FCCD-A995-4576-B01F-234630154E96}"
$assemblyName = "AtpThumbnailProvider, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"
$className = "AtomicaPrintLab.Shell.AtpThumbnailProvider"
$frameworkDir = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$mscoree = Join-Path $frameworkDir "mscoree.dll"

if (-not [Environment]::Is64BitOperatingSystem) {
    throw "O provedor de miniaturas ATP requer Windows 64 bits."
}

$sourceDll = Join-Path $PSScriptRoot "AtpThumbnailProvider.dll"
if (-not (Test-Path -LiteralPath $sourceDll)) {
    throw "AtpThumbnailProvider.dll não foi encontrado. Extraia todos os arquivos do pacote antes de instalar."
}
if (-not (Test-Path -LiteralPath $mscoree)) {
    throw ".NET Framework 4.x não foi encontrado neste Windows."
}

$installDir = Join-Path $env:LOCALAPPDATA "Atômica Print Lab\ATP Preview"
New-Item -ItemType Directory -Path $installDir -Force | Out-Null
$installedDll = Join-Path $installDir "AtpThumbnailProvider.dll"
Copy-Item -LiteralPath $sourceDll -Destination $installedDll -Force
$codeBase = ([Uri]$installedDll).AbsoluteUri

# Registro COM por usuário: não exige privilégios de administrador e não altera
# o aplicativo padrão associado à extensão .atp.
$clsidKey = "HKCU:\Software\Classes\CLSID\$providerClsid"
$inprocKey = Join-Path $clsidKey "InprocServer32"
New-Item -Path $inprocKey -Force | Out-Null
Set-Item -Path $inprocKey -Value "mscoree.dll"
New-ItemProperty -Path $inprocKey -Name "ThreadingModel" -Value "Both" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $inprocKey -Name "Class" -Value $className -PropertyType String -Force | Out-Null
New-ItemProperty -Path $inprocKey -Name "Assembly" -Value $assemblyName -PropertyType String -Force | Out-Null
New-ItemProperty -Path $inprocKey -Name "RuntimeVersion" -Value "v4.0.30319" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $inprocKey -Name "CodeBase" -Value $codeBase -PropertyType String -Force | Out-Null

$extensionKeys = @(
    "HKCU:\Software\Classes\.atp\ShellEx\$thumbnailIid",
    "HKCU:\Software\Classes\SystemFileAssociations\.atp\ShellEx\$thumbnailIid"
)
foreach ($key in $extensionKeys) {
    New-Item -Path $key -Force | Out-Null
    Set-Item -Path $key -Value $providerClsid
}

# Atualiza as associações e invalida a visão anterior do Explorer.
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class AtpShellNotify {
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
"@
[AtpShellNotify]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Host ""
Write-Host "Miniaturas de projetos .atp instaladas para este usuário." -ForegroundColor Green
Write-Host "Feche e abra novamente as janelas do Explorador de Arquivos."
Write-Host "No Explorer, use Ícones médios, grandes ou extragrandes para visualizar a capa."
