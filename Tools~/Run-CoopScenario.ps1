param(
    [string]$ProjectRoot = 'C:\Dev\MP2',
    [ValidateRange(2,8)][int]$Players = 2,
    [ValidateSet('Baseline','Adverse','Rejoin','Mismatch','Capacity','HostLoss','HostCrash','SteamGate')][string]$Scenario = 'Baseline',
    [int]$DurationSeconds = 24,
    [int]$Port = 17770
)
$ErrorActionPreference = 'Stop'
$taskProject = [IO.Path]::GetFullPath($ProjectRoot)
if ($taskProject -notin @('C:\Dev\MP2','C:\Dev\MP2N')) { throw 'Private probe orchestrator accepts only MP2 / MP2N fixtures.' }
$taskEvidence = $taskProject + 'E'
$taskPlayer = Join-Path $taskEvidence $(if ($Scenario -eq 'Adverse') { 'WinDev\CoopProbe.exe' } else { 'WinMono\CoopProbe.exe' })
if (-not (Test-Path -LiteralPath $taskPlayer)) { throw 'Build the isolated co-op probe first.' }
$taskBuild = Get-Content -LiteralPath (Join-Path $taskEvidence $(if ($Scenario -eq 'Adverse') { 'WindowsDevelopmentBuild.json' } else { 'WindowsBuild.json' })) -Raw | ConvertFrom-Json
if (-not $taskBuild.success -or $taskBuild.candidate -notmatch '^[a-f0-9]{40}$') { throw 'The player build must record its exact package candidate.' }
if ($Scenario -eq 'Adverse' -and -not $taskBuild.development) { throw 'FishNet simulation requires a development build.' }
$taskRoot = Join-Path $taskEvidence ($Scenario + '-' + $Players + '-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $taskRoot | Out-Null
$taskCapture = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() + ($DurationSeconds * 1000)
$taskProcesses = [Collections.Generic.List[object]]::new()
function Start-CoopProbe([string]$Role, [int]$Index, [bool]$Failure, [long]$Capture, [bool]$Reconnect) {
    $taskOutput = Join-Path $taskRoot ($Index.ToString() + '.json')
    $taskLog = Join-Path $taskRoot ($Index.ToString() + '.log')
    $taskArgs = @('-batchmode','-nographics','-job-worker-count','2','-logFile',$taskLog,'--coop-role',$Role,'--coop-out',$taskOutput,'--coop-capture',$Capture.ToString(),'--coop-port',$Port.ToString(),'--coop-expected',$Players.ToString())
    if ($Failure) { $taskArgs += @('--coop-failure','1') }
    if ($Reconnect) { $taskArgs += @('--coop-reconnect','1') }
    if ($Scenario -eq 'Adverse') { $taskArgs += @('--coop-latency','50','--coop-jitter','10','--coop-loss','0.02') }
    $taskProcess = Start-Process -FilePath $taskPlayer -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
    $taskProcesses.Add([pscustomobject]@{Process=$taskProcess;Output=$taskOutput;Role=$Role;Index=$Index})
}
if ($Scenario -eq 'SteamGate') { Start-CoopProbe 'steam_gate' 0 $false $taskCapture $false }
else {
    $taskHostCapture = if ($Scenario -eq 'HostLoss') { $taskCapture - 6000 } else { $taskCapture }
    Start-CoopProbe 'host' 0 $false $taskHostCapture $false
    Start-Sleep -Seconds 2
    for ($taskIndex=1; $taskIndex -lt $Players; $taskIndex++) {
        Start-CoopProbe 'client' $taskIndex ($Scenario -in @('HostLoss','HostCrash')) $taskCapture ($Scenario -eq 'Rejoin' -and $taskIndex -eq 1)
    }
    if ($Scenario -eq 'Mismatch') { Start-CoopProbe 'mismatch' $Players $true $taskCapture $false }
    if ($Scenario -eq 'Capacity') { Start-Sleep -Seconds 3; Start-CoopProbe 'client' $Players $true $taskCapture $false }
}
$taskDeadline = [DateTime]::UtcNow.AddSeconds($DurationSeconds + 120)
$taskCrashAt = [DateTime]::UtcNow.AddSeconds(8)
$taskCrashed = $false
while (@($taskProcesses | Where-Object { -not $_.Process.HasExited }).Count -gt 0) {
    if ($Scenario -eq 'HostCrash' -and -not $taskCrashed -and [DateTime]::UtcNow -ge $taskCrashAt) {
        if ($taskProcesses[0].Process.HasExited) { throw 'Host exited before the explicit crash simulation.' }
        $taskProcesses[0].Process.Kill(); $taskCrashed=$true
    }
    if ([DateTime]::UtcNow -gt $taskDeadline) { throw ('Owned probe did not exit in its bounded interval. Inspect ' + $taskRoot) }
    Start-Sleep -Milliseconds 500
}
$taskRecords = @()
foreach ($taskItem in $taskProcesses) {
    if ($Scenario -eq 'HostCrash' -and $taskItem.Index -eq 0) { continue }
    if (-not (Test-Path -LiteralPath $taskItem.Output)) { throw ('Missing process receipt: ' + $taskItem.Output) }
    $taskRecord = Get-Content -LiteralPath $taskItem.Output -Raw | ConvertFrom-Json
    $taskRecords += $taskRecord
    if ($taskItem.Process.ExitCode -ne 0 -or -not $taskRecord.success) { throw ('Probe failed: ' + $taskItem.Output + '; exit ' + $taskItem.Process.ExitCode + '; ' + $taskRecord.error) }
    if ($Scenario -in @('HostLoss','HostCrash') -and $taskItem.Role -eq 'client' -and (-not $taskRecord.wasConnected -or $taskRecord.state -ne 'FAILED')) { throw 'Host-loss client must first connect and then observe an explicit failed session.' }
    if ($Scenario -eq 'Adverse' -and (-not $taskRecord.developmentBuild -or $taskRecord.probeEchoSamples -lt 4 -or $taskRecord.probeEchoP95 -lt 60)) { throw 'Injected delay was not independently observed; reject this adverse-condition run.' }
}
$taskMaximumPositionError = 0.0
if ($Scenario -notin @('SteamGate','HostLoss','HostCrash','Rejoin')) {
    $taskHost = $taskRecords[0]
    foreach ($taskRecord in $taskRecords | Where-Object { $_.wasConnected -and $_.role -ne 'host' }) {
        foreach ($taskPosition in $taskHost.positions) {
            $taskPeer = @($taskRecord.positions | Where-Object { $_.owner -eq $taskPosition.owner })
            if ($taskPeer.Count -ne 1) { throw 'A ready peer is missing an authoritative pawn at capture.' }
            $taskError = [Math]::Sqrt([Math]::Pow($taskPosition.x-$taskPeer[0].x,2)+[Math]::Pow($taskPosition.z-$taskPeer[0].z,2))
            $taskMaximumPositionError = [Math]::Max($taskMaximumPositionError,$taskError)
        }
    }
    if ($taskMaximumPositionError -gt 0.02) { throw ('Settled authority disagreement exceeds 2cm: ' + $taskMaximumPositionError) }
}
$taskLock = Get-Content -LiteralPath (Join-Path $taskProject 'Packages\packages-lock.json') -Raw | ConvertFrom-Json
$taskResult = [ordered]@{result='passed';scenario=$Scenario;players=$Players;processes=$taskProcesses.Count;candidate=$taskBuild.candidate;unity=$taskRecords[0].unityVersion;backend='Mono';stripping='High';transport='Tugboat';maximumSettledPositionErrorMetres=$taskMaximumPositionError;evidence=$taskRoot;scope='Separate local Windows processes; received segments exclude transport overhead/retries. SteamGate checks native-off rejection only.'}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Scenario.json'),($taskResult | ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
$taskResult | ConvertTo-Json -Depth 6
