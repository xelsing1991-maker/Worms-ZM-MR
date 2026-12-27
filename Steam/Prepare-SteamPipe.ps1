<#
.SYNOPSIS
Создаёт локальные файлы VDF для SteamPipe. Не запускает SteamCMD.
.DESCRIPTION
Соберите игру через Build_Steam.bat и укажите AppID и Windows DepotID из Steamworks.
Без -PrepareUpload включён режим Preview. Параметр создаёт отдельный VDF для загрузки
без публикации в ветку. С ключом -LocalOnly проверяет контент и создаёт ZIP без AppID. Запуск игры в Steamworks — CATS ARMAGEDON.exe, для VR — с аргументом -openxr.
#>
[CmdletBinding(DefaultParameterSetName='Steam')]
param(
    [Parameter(Mandatory,ParameterSetName='Steam')][ValidateRange(1,4294967295)][uint32]$AppID,
    [Parameter(Mandatory,ParameterSetName='Steam')][ValidateRange(1,4294967295)][uint32]$DepotID,
    [Parameter(ParameterSetName='Steam')][switch]$PrepareUpload,
    [Parameter(Mandatory,ParameterSetName='Local')][switch]$LocalOnly
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Builds\CatsSteam'))
$content = Join-Path $root 'content'
foreach ($file in 'CATS ARMAGEDON.exe','UnityPlayer.dll','CATS ARMAGEDON_Data\globalgamemanagers','LICENSE.txt','THIRD_PARTY_NOTICES.txt') {
    if (!(Test-Path -LiteralPath (Join-Path $content $file) -PathType Leaf)) {
        throw "Нет файла $file. Соберите игру с помощью Build_Steam.bat."
    }
}
$scripts = Join-Path $root 'scripts'
New-Item -ItemType Directory -Force -Path $scripts,(Join-Path $root 'output') | Out-Null
$version = (Get-Content -LiteralPath (Join-Path $content 'version.txt') -Raw).Trim()
if ($LocalOnly) {
    $appInfo=Get-Content -LiteralPath (Join-Path $content 'CATS ARMAGEDON_Data/app.info')
    $exe=[IO.File]::ReadAllBytes((Join-Path $content 'CATS ARMAGEDON.exe'))
    $header=[BitConverter]::ToInt32($exe,0x3c)
    if([BitConverter]::ToUInt16($exe,($header+4)) -ne 0x8664){throw 'Ожидался Windows x64.'}
    if($appInfo[1] -ne 'CATS ARMAGEDON' -or $version -notmatch '^\d+\.\d+\.\d+$'){throw 'Проверьте название и версию приложения.'}
    $unexpected=Get-ChildItem -LiteralPath $content -File -Recurse | Where-Object {
        $_.FullName -match '(?i)([.](?:log|pdb|jks|keystore|pfx|pem|key|env|zip|bak)$|DoNotShip|BackUpThisFolder|steam_appid.txt|credentials|password|\.git[\\/])'
    }
    if ($unexpected) {throw 'Посторонние файлы в content. Проверьте комплект поставки.'}
    $archive = Join-Path $root "CATS-ARMAGEDON-$version-Win64.zip"
    if (Test-Path -LiteralPath $archive) {
        $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
        $archive = Join-Path $root "CATS-ARMAGEDON-$version-$stamp-Win64.zip"
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($content,$archive,[IO.Compression.CompressionLevel]::Fastest,$false)
    Get-Item -LiteralPath $archive |Select-Object FullName,Length
    return
}
$preview = if ($PrepareUpload) { '0' } else { '1' }
$mode = if ($PrepareUpload) { 'upload' } else { 'preview' }
$depot = "depot_build_$DepotID.vdf"
$app = "app_build_" + $AppID + "_$mode.vdf"
@"
"AppBuild"
{
    "AppID" "$AppID"
    "Desc" "CATS ARMAGEDON Windows x64 $version"
    "Preview" "$preview"
    "BuildOutput" "..\output"
    "ContentRoot" "..\content"
    "Depots"
    {
        "$DepotID" "$depot"
    }
}
"@ | Set-Content -LiteralPath (Join-Path $scripts $app) -Encoding utf8NoBOM
@"
"DepotBuild"
{
    "DepotID" "$DepotID"
    "FileMapping"
    {
        "LocalPath" "*"
        "DepotPath" "."
        "Recursive" "1"
    }
    "FileExclusion" "*.pdb"
    "FileExclusion" "*.log"
    "FileExclusion" "steam_appid.txt"
    "FileExclusion" "*DoNotShip*"
    "FileExclusion" "*BackUpThisFolder*"
}
"@ | Set-Content -LiteralPath (Join-Path $scripts $depot) -Encoding utf8NoBOM
Write-Host "Подготовлено локально ($mode). Отправка не выполнялась."
Get-Item -LiteralPath (Join-Path $scripts $app),(Join-Path $scripts $depot) | Select-Object -ExpandProperty FullName
