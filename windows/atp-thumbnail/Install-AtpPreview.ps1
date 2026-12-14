$ErrorActionPreference = "Stop"

$providerClsid = "{A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61}"
$thumbnailIid = "{E357FCCD-A995-4576-B01F-234630154E96}"
$frameworkDir = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$regasm = Join-Path $frameworkDir "RegAsm.exe"

if (-not [Environment]::Is64BitOperatingSystem) {
    throw "O provedor de miniaturas ATP requer Windows 64 bits."
}

$sourceDll = Join-Path $PSScriptRoot "AtpThumbnailProvider.dll"
if (-not (Test-Path -LiteralPath $sourceDll)) {
    throw "AtpThumbnailProvider.dll não foi encontrado. Extraia todos os arquivos do pacote antes de instalar."
}
if (-not (Test-Path -LiteralPath $regasm)) {
    throw ".NET Framework 4.x não foi encontrado neste Windows."
}

$installDir = Join-Path $env:LOCALAPPDATA "Atômica Print Lab\ATP Preview"
New-Item -ItemType Directory -Path $installDir -Force | Out-Null
$installedDll = Join-Path $installDir "AtpThumbnailProvider.dll"
Copy-Item -LiteralPath $sourceDll -Destination $installedDll -Force

# O RegAsm gera os valores COM corretos para ativação pelo CLR. Em vez de
# gravar em HKCR/HKLM, convertemos as chaves para HKCU\Software\Classes.
$tempReg = Join-Path $env:TEMP ("AtpPreview-" + [Guid]::NewGuid().ToString("N") + ".reg")
try {
    & $regasm /nologo /codebase "/regfile:$tempReg" $installedDll
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $tempReg)) {
        throw "Não foi possível preparar o registro COM do provedor ATP."
    }

    $regText = Get-Content -LiteralPath $tempReg -Raw
    $regText = $regText.Replace("HKEY_CLASSES_ROOT", "HKEY_CURRENT_USER\Software\Classes")
    Set-Content -LiteralPath $tempReg -Value $regText -Encoding Unicode
    & reg.exe import $tempReg | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "O Windows não aceitou o registro COM do provedor ATP."
    }

    # O Shell do Windows exige modelo Apartment para manipuladores de extensão.
    # O RegAsm costuma registrar classes .NET como Both; corrigimos explicitamente.
    $inprocKey = "HKCU:\Software\Classes\CLSID\$providerClsid\InprocServer32"
    if (-not (Test-Path -LiteralPath $inprocKey)) {
        throw "O registro COM do provedor ATP não criou a chave InprocServer32."
    }

    # Algumas versões do RegAsm /regfile não preservam o CodeBase na importação
    # para HKCU. Gravamos explicitamente os metadados do CLR para que a ativação
    # COM encontre a DLL instalada no perfil deste usuário.
    $assemblyFullName = [System.Reflection.AssemblyName]::GetAssemblyName($installedDll).FullName
    $codeBase = ([System.Uri]$installedDll).AbsoluteUri
    Set-Item -LiteralPath $inprocKey -Value "mscoree.dll"
    Set-ItemProperty -LiteralPath $inprocKey -Name "ThreadingModel" -Value "Apartment"
    Set-ItemProperty -LiteralPath $inprocKey -Name "Class" -Value "AtomicaPrintLab.Shell.AtpThumbnailProvider"
    Set-ItemProperty -LiteralPath $inprocKey -Name "Assembly" -Value $assemblyFullName
    Set-ItemProperty -LiteralPath $inprocKey -Name "RuntimeVersion" -Value "v4.0.30319"
    Set-ItemProperty -LiteralPath $inprocKey -Name "CodeBase" -Value $codeBase
}
finally {
    Remove-Item -LiteralPath $tempReg -Force -ErrorAction SilentlyContinue
}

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
