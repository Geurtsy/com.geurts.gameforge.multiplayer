param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath($Root)
$taskPackage = Get-Content -LiteralPath (Join-Path $taskRoot 'package.json') -Raw | ConvertFrom-Json
$taskCapabilities = Get-Content -LiteralPath (Join-Path $taskRoot 'ForgeCapabilities.json') -Raw | ConvertFrom-Json
$taskDocuments = Get-Content -LiteralPath (Join-Path $taskRoot 'ReleaseDocumentation.json') -Raw | ConvertFrom-Json
if ($taskPackage.name -ne $taskCapabilities.packageId -or $taskPackage.name -ne $taskDocuments.packageId) { throw 'Package identities differ.' }
if ($taskPackage.version -ne $taskCapabilities.packageVersion -or $taskPackage.version -ne $taskDocuments.packageVersion) { throw 'Package versions differ.' }
if ($taskPackage.version -ne '0.2.0') { throw 'Update the networking-candidate source gate deliberately for a new release.' }
$taskBrick = [IO.File]::ReadAllText((Join-Path $taskRoot 'Runtime/MultiplayerPrayersBrick.cs'))
if (-not $taskBrick.Contains('PackageVersion = "' + $taskPackage.version + '"')) { throw 'Runtime version differs.' }
$taskIntegrationRoot = Join-Path $taskRoot 'Integrations~\Steam'
$taskIntegration = Get-Content -LiteralPath (Join-Path $taskIntegrationRoot 'package.json') -Raw | ConvertFrom-Json
$taskIntegrationCapabilities = Get-Content -LiteralPath (Join-Path $taskIntegrationRoot 'ForgeCapabilities.json') -Raw | ConvertFrom-Json
$taskIntegrationDocuments = Get-Content -LiteralPath (Join-Path $taskIntegrationRoot 'ReleaseDocumentation.json') -Raw | ConvertFrom-Json
if ($taskIntegration.version -ne $taskPackage.version -or $taskIntegrationCapabilities.packageVersion -ne $taskIntegration.version -or $taskIntegrationDocuments.packageVersion -ne $taskIntegration.version) { throw 'Steam integration cohort versions differ.' }
if ($taskIntegration.name -ne $taskIntegrationCapabilities.packageId -or $taskIntegration.name -ne $taskIntegrationDocuments.packageId) { throw 'Steam integration identities differ.' }
foreach ($taskDependency in $taskIntegration.dependencies.PSObject.Properties) {
    if ($taskDependency.Value -match '(git|https?|file):') { throw 'Steam integration prerequisite is not semantic.' }
    if (@($taskIntegrationCapabilities.prerequisites | Where-Object { $_.id -eq $taskDependency.Name -and $_.required -and $_.minimumVersion -eq $taskDependency.Value }).Count -ne 1) { throw 'Steam integration prerequisite mismatch.' }
}
foreach ($taskDocument in $taskIntegrationDocuments.currentDocuments) { if (-not (Test-Path -LiteralPath (Join-Path $taskIntegrationRoot $taskDocument))) { throw 'Missing Steam integration guide.' } }
foreach ($taskFile in Get-ChildItem -LiteralPath $taskIntegrationRoot -File -Recurse) {
    if ($taskFile.Extension -ne '.meta' -and -not (Test-Path -LiteralPath ($taskFile.FullName + '.meta'))) { throw ('Missing integration import metadata: ' + $taskFile.FullName) }
}
foreach ($taskDependency in $taskPackage.dependencies.PSObject.Properties) {
    if ($taskDependency.Value -match '(git|https?|file):') { throw 'A package dependency contains a non-semantic source.' }
    $taskMatch = @($taskCapabilities.prerequisites | Where-Object { $_.id -eq $taskDependency.Name -and $_.required -and $_.minimumVersion -eq $taskDependency.Value })
    if ($taskMatch.Count -ne 1) { throw ('Prerequisite mismatch: ' + $taskDependency.Name) }
}
foreach ($taskFeature in $taskCapabilities.features) {
    if ($taskFeature.id -notmatch '^[a-z0-9]+(?:_[a-z0-9]+)*$') { throw 'Invalid feature ID.' }
    if (-not $taskFeature.implemented -and @($taskFeature.operations).Count) { throw 'A planned feature declares operations.' }
}
if (@($taskCapabilities.operations).Count) { throw 'No ForgeOperations provider is implemented by this networking candidate.' }
foreach ($taskDocument in $taskDocuments.currentDocuments) { if (-not (Test-Path -LiteralPath (Join-Path $taskRoot $taskDocument) -PathType Leaf)) { throw ('Missing guide: ' + $taskDocument) } }
$taskMax = 0; $taskCount = 0
foreach ($taskFile in Get-ChildItem -LiteralPath $taskRoot -File -Recurse -Force | Where-Object { $_.FullName -notmatch '[\\/]\.git[\\/]' }) {
    $taskCount++; $taskMax = [Math]::Max($taskMax, $taskFile.FullName.Length)
    if ($taskFile.FullName.Length -ge 260) { throw ('Path exceeds limit: ' + $taskFile.FullName) }
    $taskRelative = $taskFile.FullName.Substring($taskRoot.Length + 1)
    if ($taskRelative -notmatch '[~]|(^|[\\/])\.' -and $taskFile.Extension -ne '.meta' -and -not (Test-Path -LiteralPath ($taskFile.FullName + '.meta'))) { throw ('Missing Unity import metadata: ' + $taskRelative) }
    if ($taskFile.Extension -in @('.cs','.md','.json','.asmdef','.xml','.ps1') -or $taskFile.Name -in @('.gitattributes','.gitignore')) {
        $taskText = [IO.File]::ReadAllText($taskFile.FullName)
        if ($taskText -match '(?<!\r)\n|\r(?!\n)') { throw ('Authored text is not CRLF: ' + $taskFile.FullName) }
        if ($taskFile.Extension -in @('.json','.asmdef')) { $null = $taskText | ConvertFrom-Json }
        if ($taskFile.Extension -eq '.cs' -and -not $taskText.StartsWith('// IMPORTANT: This script must comply with')) { throw ('Missing reusable-source header: ' + $taskFile.FullName) }
        if ($taskFile.Extension -eq '.cs' -and $taskFile.FullName.StartsWith((Join-Path $taskRoot 'Runtime'))) {
            if ($taskText -match '\busing UnityEditor|\busing Steamworks|\bDontDestroyOnLoad\s*\(') { throw 'Unexpected runtime ownership/dependency boundary.' }
        }
    }
}
[PSCustomObject]@{ Result='passed'; Package=$taskPackage.name; Version=$taskPackage.version; Files=$taskCount; MaximumSourcePathLength=$taskMax; Scope='Static networking source checks only; Unity/native/network acceptance is separate.' } | ConvertTo-Json
