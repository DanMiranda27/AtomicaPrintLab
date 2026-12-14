$ErrorActionPreference = "Stop"

$providerClsid = "{A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61}"
$thumbnailIid = "{E357FCCD-A995-4576-B01F-234630154E96}"

$keys = @(
    "HKCU:\Software\Classes\.atp\ShellEx\$thumbnailIid",
    "HKCU:\Software\Classes\SystemFileAssociations\.atp\ShellEx\$thumbnailIid",
    "HKCU:\Software\Classes\CLSID\$providerClsid"
)
foreach ($key in $keys) {
    if (Test-Path -LiteralPath $key) {
        Remove-Item -LiteralPath $key -Recurse -Force
    }
}

$installDir = Join-Path $env:LOCALAPPDATA "Atômica Print Lab\ATP Preview"
if (Test-Path -LiteralPath $installDir) {
    try {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
    catch {
        Write-Warning "Feche todas as janelas do Explorer e remova manualmente: $installDir"
    }
}

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class AtpShellNotify {
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
"@
[AtpShellNotify]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
Write-Host "Suporte às miniaturas .atp removido." -ForegroundColor Yellow
