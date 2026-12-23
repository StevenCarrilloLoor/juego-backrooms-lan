# Compila el instalador y deja en «PARA COMPARTIR - Escape LAN <versión>» los dos archivos que se suben a GitHub: el .exe, que lleva todo dentro,
# y el ZIP para copiarlo a mano. La versión es la de src\Launcher\Launcher.csproj. Los nombres no llevan espacios (GitHub los cambia) ni versión
# (así el enlace de descarga del README sirve siempre).
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1      (con Escape the Backrooms cerrado)
$ErrorActionPreference='Stop'
$project=$PSScriptRoot
$version=([xml](Get-Content -LiteralPath "$project\src\Launcher\Launcher.csproj" -Raw)).Project.PropertyGroup.Version
$loader=Join-Path $project 'investigacion\loader'
$name="PARA COMPARTIR - Escape LAN $version"
$out=Join-Path $project $name
if(Test-Path -LiteralPath $out) { throw "Ya existe «$name». Muévelo a otra carpeta o sube la versión." }
$work=Join-Path $env:TEMP ('etblan-build-'+[guid]::NewGuid().ToString('N'))
$stage="$work\payload"
New-Item -ItemType Directory -Path "$stage\ue4ss\Mods\ETBLAN\Scripts" -Force | Out-Null
try {
    Copy-Item -LiteralPath "$loader\dwmapi.dll" -Destination $stage
    foreach($f in @('UE4SS.dll','UE4SS-settings.ini','LICENSE')) { Copy-Item -LiteralPath "$loader\ue4ss\$f" -Destination "$stage\ue4ss" }
    Copy-Item -LiteralPath "$loader\ue4ss\Mods\shared" -Destination "$stage\ue4ss\Mods" -Recurse
    Copy-Item -LiteralPath "$project\src\ETBLAN\Scripts\main.lua" -Destination "$stage\ue4ss\Mods\ETBLAN\Scripts"
    Copy-Item -LiteralPath "$project\src\ETBLAN\config.txt" -Destination "$stage\ue4ss\Mods\ETBLAN"
    Compress-Archive -Path "$stage\*" -DestinationPath "$project\src\Launcher\Payload.zip" -Force
    # Sin obj ni bin: guardan rutas absolutas y MSBuild puede no recompilar tras restaurar un archivo con fecha vieja.
    foreach($d in @('obj','bin')) { $p="$project\src\Launcher\$d"; if(Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
    & 'C:\Program Files\dotnet\dotnet.exe' build "$project\src\Launcher\Launcher.csproj" -c Release -o "$work\exe" --nologo -v q
    if($LASTEXITCODE -ne 0) { throw 'Error de compilación' }
    $exe="$work\exe\Escape-LAN-Instalar.exe"; $report="$work\autopruebas.txt"
    $t=Start-Process -FilePath $exe -ArgumentList '--self-test',"`"$report`"" -Wait -PassThru -RedirectStandardError "$work\error.txt"
    if($t.ExitCode -ne 0) { throw "Autopruebas del instalador: FALLAN. $(Get-Content -LiteralPath "$work\error.txt" -TotalCount 2)" }
    # A mano: lo mismo que pone el instalador, con la lista de mods ya hecha.
    $mano="$work\mano"; $win64="$mano\Copiar en Win64"
    New-Item -ItemType Directory -Path $mano | Out-Null
    Copy-Item -LiteralPath $stage -Destination $win64 -Recurse
    [IO.File]::WriteAllText("$win64\ue4ss\Mods\mods.txt","ETBLAN : 1`r`n")
    $leeme=[IO.File]::ReadAllText("$project\src\LEEME-a-mano.txt"); if(-not $leeme.Contains('@VERSION@')) { throw 'LEEME-a-mano.txt no dice @VERSION@' }
    [IO.File]::WriteAllText("$mano\LEEME.txt",$leeme.Replace('@VERSION@',$version),(New-Object Text.UTF8Encoding $true))
    New-Item -ItemType Directory -Path $out | Out-Null
    Copy-Item -LiteralPath $exe -Destination $out
    & "$env:SystemRoot\System32\tar.exe" -a -c -f "$out\Escape-LAN-a-mano.zip" -C $mano 'LEEME.txt' 'Copiar en Win64'     # tar escribe las rutas con / (Compress-Archive de 5.1, no)
    if($LASTEXITCODE -ne 0) { throw 'No se pudo crear el ZIP' }
    Get-Content -LiteralPath $report -Encoding UTF8
    Get-FileHash -LiteralPath "$out\Escape-LAN-Instalar.exe","$out\Escape-LAN-a-mano.zip" | ForEach-Object { "$($_.Hash)  $(Split-Path $_.Path -Leaf)" }
} finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
