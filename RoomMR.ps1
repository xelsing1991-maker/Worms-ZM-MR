param([Parameter(Mandatory)][ValidateSet('Quest','Development','PCVR','Steam','Tests','Validate','Logs','Install','EditMode','PlayMode','Stress','Atlas')][string]$Action)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$version = ((Get-Content ProjectSettings/ProjectVersion.txt -TotalCount 1) -split ' ')[1]
$editor = $env:UNITY_EDITOR
if (!$editor) { $editor = "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" }
New-Item -Path Logs,Builds -ItemType Directory -Force | Out-Null
if ($Action -in 'Install','Logs') {
    $adb = $env:ADB
    if (!$adb) { $adb = Join-Path (Split-Path $editor) 'Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe' }
    if (!(Test-Path -LiteralPath $adb)) { $adb = (Get-Command adb.exe -ErrorAction Stop).Source }
    if ($Action -eq 'Install') {
        if (!(Test-Path -LiteralPath 'Builds/CATS-ARMAGEDON.apk')) { throw 'Сначала соберите APK.' }
        & $adb install -r Builds/CATS-ARMAGEDON.apk
    } else {
        & $adb logcat -d -v threadtime 'Unity:V' 'AndroidRuntime:E' '*:S' > Logs/QuestDevice.log
    }
    exit $LASTEXITCODE
}
if (!(Test-Path -LiteralPath $editor)) { throw "Укажите UNITY_EDITOR для Unity $version." }
$steps = if ($Action -eq 'Tests') {'EditMode','PlayMode','Stress'} else {$Action}
foreach ($step in $steps) {
    $log = "$PSScriptRoot\Logs\$step.log"
    $target = if ($step -in 'PCVR','Steam','Atlas') {'Win64'} else {'Android'}
    $options = "-batchmode -projectPath ""$PSScriptRoot"" -buildTarget $target -logFile ""$log"""
    $tests = $step -in 'EditMode','PlayMode','Stress'
    if ($tests) {
        $mode = if ($step -eq 'Stress') {'PlayMode'} else {$step}
        $xml = "$PSScriptRoot\Logs\$step-$([guid]::NewGuid().ToString('N')).xml"
        $filter = switch ($step) {
            Stress {'RoomMR.Stress.ConsecutiveMatches'}
            PlayMode {'RoomMR.PlayMode.BattleTests'}
            EditMode {'RoomMR.EditMode.RoomTests'}
        }
        $options += " -runTests -testPlatform $mode -testFilter $filter -testResults ""$xml"""
    } else {
        $method = switch ($step) {
            Quest {'RoomBattleBuild.BuildAndroid'}
            Development {'RoomBattleBuild.BuildDevelopment'}
            PCVR {'RoomBattleBuild.BuildPCVR'}
            Steam {'RoomBattleBuild.BuildSteam'}
            Atlas {'RoomBattle.CatsArmagedonSetup.Bake'}
            Validate {'RoomMRTools.ValidateBatch'}
        }
        $options += " -quit -executeMethod $method"
    }
    Write-Host "$step  $log"
    $p = Start-Process -FilePath $editor -ArgumentList $options -PassThru -WindowStyle Hidden
    $p.WaitForExit()
    if ($tests -and (Test-Path -LiteralPath $xml)) {
        $report = ([xml](Get-Content $xml -Raw)).'test-run'
        Move-Item -LiteralPath $xml -Destination "Logs/$step.xml" -Force
        Write-Host "$step  $($report.result)  $($report.passed)/$($report.total)"
        if ([int]$report.passed -lt 1 -or $report.result -ne 'Passed') { exit 2 }
    } elseif ($tests) { throw "Нет результатов тестов. См. $log" }
    if ($p.ExitCode -ne 0) { throw "Unity завершилась с кодом $($p.ExitCode). См. $log" }
}
