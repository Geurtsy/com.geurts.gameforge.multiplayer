param(
    [string]$ProjectRoot = 'C:\Dev\MPT',
    [string]$PackageRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$VendorProject = 'C:\Dev\SRP',
    [string]$MinimumProject = 'C:\Dev\SR',
    [string]$FishNetRoot = 'C:\Dev\MPN',
    [string]$FishySteamworksRoot = 'C:\Dev\MPF'
)
$ErrorActionPreference = 'Stop'
$taskTarget = [IO.Path]::GetFullPath($ProjectRoot)
if (Test-Path -LiteralPath $taskTarget) { throw ('Fixture target must not already exist: ' + $taskTarget) }
$taskCandidate = (git -C $PackageRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $taskCandidate -notmatch '^[a-f0-9]{40}$') { throw 'Commit the exact package candidate before creating a Git-resolved fixture.' }
$taskVendorRoot = Join-Path $VendorProject 'Assets\Plugins'
$taskInputs = @('Assets\Plugins','ProjectSettings','Packages\manifest.json')
foreach ($taskInput in $taskInputs) { if (-not (Test-Path -LiteralPath (Join-Path $VendorProject $taskInput))) { throw ('Missing fixture input: ' + $taskInput) } }
foreach ($taskFile in Get-ChildItem -LiteralPath $taskVendorRoot -File -Recurse) {
    $taskDestination = Join-Path (Join-Path $taskTarget 'Assets\Plugins') $taskFile.FullName.Substring($taskVendorRoot.Length + 1)
    if ($taskDestination.Length -ge 260) { throw ('Over-limit private vendor destination: ' + $taskDestination) }
}
$taskGeneratedEstimate = Join-Path $taskTarget 'Library\PackageCache\com.geurts.gameforge.multiplayerprayers@123456789abc\Tests\Editor\MultiplayerFoundationTests.cs'
if ($taskGeneratedEstimate.Length + 50 -ge 260) { throw ('Insufficient cache/temp reserve: ' + $taskGeneratedEstimate) }
New-Item -ItemType Directory -Path (Join-Path $taskTarget 'Assets'),(Join-Path $taskTarget 'Packages') | Out-Null
Copy-Item -LiteralPath $taskVendorRoot -Destination (Join-Path $taskTarget 'Assets\Plugins') -Recurse
Copy-Item -LiteralPath (Join-Path $VendorProject 'ProjectSettings') -Destination (Join-Path $taskTarget 'ProjectSettings') -Recurse
Copy-Item -LiteralPath (Join-Path $MinimumProject 'ProjectSettings\ProjectVersion.txt') -Destination (Join-Path $taskTarget 'ProjectSettings\ProjectVersion.txt') -Force
$taskOriginal = Get-Content -LiteralPath (Join-Path $VendorProject 'Packages\manifest.json') -Raw | ConvertFrom-Json
$taskDependencies = [ordered]@{}
foreach ($taskProperty in $taskOriginal.dependencies.PSObject.Properties) {
    if (-not $taskProperty.Name.StartsWith('com.geurts.gameforge.')) { $taskDependencies[$taskProperty.Name] = $taskProperty.Value }
}
$taskDependencies['com.geurts.gameforge.god'] = 'git+file:///C:/Dev/SRS/God#5e1c38f0be577c68bb4e49b0e872440d5015ac81'
$taskDependencies['com.geurts.gameforge.multiplayerprayers'] = 'git+file:///' + ([IO.Path]::GetFullPath($PackageRoot) -replace '\\','/') + '#' + $taskCandidate
$taskDependencies['com.firstgeargames.fishnet'] = 'git+file:///' + ([IO.Path]::GetFullPath($FishNetRoot) -replace '\\','/') + '?path=/Assets/FishNet#73f30cf2425dc808a4f463f0a233d386010810b3'
$taskDependencies['com.geurts.gameforge.multiplayerprayers.steam'] = 'git+file:///' + ([IO.Path]::GetFullPath($PackageRoot) -replace '\\','/') + '?path=/Integrations~/Steam#' + $taskCandidate
$taskDependencies['com.geurts.gameforge.steam'] = 'git+file:///C:/Dev/SRS/Steam#df6e482690631f580cc40e26fc3b194b59fc5216'
$taskFishyTransport = Join-Path $FishySteamworksRoot 'FishNet\Plugins\FishySteamworks'
if (-not (Test-Path -LiteralPath $taskFishyTransport)) { throw 'Acquire the pinned unmodified FishySteamworks source before creating the networking fixture.' }
$taskFishyCommit = (git -C $FishySteamworksRoot rev-parse HEAD).Trim()
if ($taskFishyCommit -ne '21e858249249e2c322365fe9fefbe865f290b0d9' -or @(git -C $FishySteamworksRoot status --porcelain).Count) { throw 'FishySteamworks fixture source must be the clean inspected pin.' }
Copy-Item -LiteralPath $taskFishyTransport -Destination (Join-Path $taskTarget 'Assets\Plugins\FishySteamworks') -Recurse
Copy-Item -LiteralPath (Join-Path $FishySteamworksRoot 'LICENSE.txt') -Destination (Join-Path $taskTarget 'Assets\Plugins\FishySteamworks\LICENSE.txt')
$taskManifest = [ordered]@{ dependencies = $taskDependencies; testables = @('com.geurts.gameforge.multiplayerprayers','com.geurts.gameforge.multiplayerprayers.steam') }
$taskText = ($taskManifest | ConvertTo-Json -Depth 10) -replace "`r?`n", "`r`n"
[IO.File]::WriteAllText((Join-Path $taskTarget 'Packages\manifest.json'), $taskText + "`r`n", [Text.UTF8Encoding]::new($false))
$taskEvidenceRoot = $taskTarget + 'E'
New-Item -ItemType Directory -Path $taskEvidenceRoot | Out-Null
$taskInitialVersion = ((Get-Content -LiteralPath (Join-Path $taskTarget 'ProjectSettings\ProjectVersion.txt') | Select-Object -First 1) -split ':\s*',2)[1]
$taskReceipt = [ordered]@{ candidate=$taskCandidate; packageRoot=$PackageRoot; project=$taskTarget; privateVendorSource=$taskVendorRoot; vendorScope='Existing licensed local fixture payload copied privately without vendor modifications or redistribution.'; initialProjectEditor=$taskInitialVersion; pathReserve=50; cacheEstimate=$taskGeneratedEstimate; cacheEstimateLength=$taskGeneratedEstimate.Length }
$taskText = ($taskReceipt | ConvertTo-Json -Depth 4) -replace "`r?`n", "`r`n"
[IO.File]::WriteAllText((Join-Path $taskEvidenceRoot 'Fixture.json'), $taskText + "`r`n", [Text.UTF8Encoding]::new($false))
$taskReceipt | ConvertTo-Json
