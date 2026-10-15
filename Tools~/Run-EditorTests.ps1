param(
    [string]$ProjectRoot = 'C:\Dev\MPT',
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.6.3f1\Editor\Unity.exe',
    [string]$AssemblyNames = 'Geurts.GameForge.MultiplayerPrayers.Editor.Tests;Geurts.GameForge.MultiplayerPrayers.Steam.Editor.Tests'
)
$ErrorActionPreference = 'Stop'
$taskProject = [IO.Path]::GetFullPath($ProjectRoot)
if (-not (Test-Path -LiteralPath (Join-Path $taskProject 'Packages\manifest.json'))) { throw 'Create the isolated Git-resolved fixture first.' }
$taskEvidence = $taskProject + 'E'
if (-not (Test-Path -LiteralPath $taskEvidence)) { New-Item -ItemType Directory -Path $taskEvidence | Out-Null }
$taskId = 'Editor-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
$taskXml = Join-Path $taskEvidence ($taskId + '.xml')
$taskLog = Join-Path $taskEvidence ($taskId + '.log')
$taskArgs = @('-batchmode','-nographics','-projectPath',('"' + $taskProject + '"'),'-runTests','-testPlatform','EditMode','-assemblyNames',$AssemblyNames,'-testResults',('"' + $taskXml + '"'),'-logFile',('"' + $taskLog + '"'))
$taskProcess = Start-Process -FilePath $UnityPath -ArgumentList $taskArgs -WindowStyle Hidden -Wait -PassThru
if (-not (Test-Path -LiteralPath $taskXml)) { throw ('Unity produced no test results. Exit ' + $taskProcess.ExitCode + '; inspect ' + $taskLog) }
[xml]$taskResult = Get-Content -LiteralPath $taskXml -Raw
$taskRun = $taskResult.'test-run'
if ($taskProcess.ExitCode -ne 0 -or [int]$taskRun.total -eq 0 -or [int]$taskRun.failed -ne 0 -or $taskRun.result -ne 'Passed') {
    throw ('Unity test run did not pass with actual executed cases. Inspect ' + $taskXml + ' and ' + $taskLog)
}
$taskLock = Get-Content -LiteralPath (Join-Path $taskProject 'Packages\packages-lock.json') -Raw | ConvertFrom-Json
$taskDependency = $taskLock.dependencies.'com.geurts.gameforge.multiplayerprayers'
if ($taskDependency.source -ne 'git' -or $taskDependency.hash -notmatch '^[a-f0-9]{40}$') { throw 'The tested package is not resolved from an exact Git source.' }
$taskManifest = Get-Content -LiteralPath (Join-Path $taskProject 'Packages\manifest.json') -Raw | ConvertFrom-Json
$taskExpected = ($taskManifest.dependencies.'com.geurts.gameforge.multiplayerprayers' -split '#')[-1]
if ($taskExpected -ne $taskDependency.hash) { throw 'Resolved test source differs from the explicit candidate manifest pin.' }
[PSCustomObject]@{Result='passed';Total=[int]$taskRun.total;Passed=[int]$taskRun.passed;Skipped=[int]$taskRun.skipped;Candidate=$taskDependency.hash;ExitCode=$taskProcess.ExitCode;Xml=$taskXml;Log=$taskLog} | ConvertTo-Json
