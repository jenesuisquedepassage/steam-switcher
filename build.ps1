# Compile Steam Switcher avec le compilateur C# fourni avec Windows (.NET Framework 4.8) : rien à installer.
# Résultat : un seul fichier SteamSwitcher.exe (icône + code source zippé à l'intérieur, aucune DLL à côté),
# copié dans le dossier de l'appli ..\SteamSwitcher\ s'il existe.
#   build.ps1          -> compile et remplace l'exe de l'appli (même si elle est ouverte)
#   build.ps1 tests    -> compile aussi bin\Tests.exe (tests du chiffrement et des fichiers Steam)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin = Join-Path $ici 'bin'
$appli = Join-Path (Split-Path $ici) 'SteamSwitcher'
New-Item -ItemType Directory -Force $bin | Out-Null

# Code source zippé, embarqué dans l'exe (Options -> « Récupérer le code source »)
$zip = Join-Path $bin 'code-source.zip'
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path "$ici\src", "$ici\tests", "$ici\build.ps1", "$ici\README.md" -DestinationPath $zip

$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Security.dll','System.Web.Extensions.dll',
          "$fw\WPF\UIAutomationClient.dll","$fw\WPF\UIAutomationTypes.dll","$fw\WPF\WindowsBase.dll") | ForEach-Object { "/r:$_" }
$src = Get-ChildItem "$ici\src\*.cs" | ForEach-Object { $_.FullName }
$opts = @('/nologo', '/optimize+', '/utf8output', '/codepage:65001', '/nowarn:0108,0219,0649', "/win32icon:$ici\src\icone.ico", "/resource:$zip,code-source.zip", "/resource:$ici\src\logo.png,logo.png", "/resource:$ici\src\icone.ico,icone.ico")
& "$fw\csc.exe" $opts /target:winexe "/out:$bin\SteamSwitcher.exe" $refs $src
if ($LASTEXITCODE -ne 0) { throw "Compilation ratee" }
if ($args -contains 'tests') {
    & "$fw\csc.exe" $opts /target:exe "/out:$bin\Tests.exe" /main:SteamSwitcher.Tests $refs ($src + "$ici\tests\Tests.cs")
    if ($LASTEXITCODE -ne 0) { throw "Compilation des tests ratee" }
} elseif (Test-Path $appli) {
    $exe = Join-Path $appli 'SteamSwitcher.exe'
    # Un exe en cours d'exécution peut être renommé : l'appli ouverte continue, le prochain lancement prend le nouveau.
    if (Test-Path $exe) {
        Remove-Item "$bin\ancien.exe" -ErrorAction SilentlyContinue
        try { Remove-Item $exe -ErrorAction Stop } catch { Move-Item $exe "$bin\ancien.exe" }
    }
    Copy-Item "$bin\SteamSwitcher.exe" $exe
    "OK : $exe mis a jour"
} else { "OK : $bin\SteamSwitcher.exe" }
