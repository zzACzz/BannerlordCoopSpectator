param(
    [Parameter(Mandatory = $true)][string]$BuildResult,
    [Parameter(Mandatory = $true)][string]$PreviousClientHash,
    [Parameter(Mandatory = $true)][string]$PreviousDedicatedHash,
    [string]$GameRoot = 'C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Bannerlord',
    [string]$DedicatedRoot = 'C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Dedicated Server',
    [string]$SaveRoot = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount and Blade II Bannerlord/Game Saves')
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$result = Get-Content -LiteralPath $BuildResult -Raw | ConvertFrom-Json
if ($result.ClientBuild.ExitCode -ne 0 -or $result.DedicatedBuild.ExitCode -ne 0 -or
    @($result.Assertions).Count -eq 0 -or @($result.Assertions | Where-Object Outcome -ne 'Pass').Count -ne 0) {
    throw 'Client and dedicated compile-only verification are required.'
}

function Get-Sha([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function Read-SaveHashes {
    Get-ChildItem -LiteralPath $SaveRoot -File -Filter '*.sav' | Sort-Object Name |
        ForEach-Object { $_.Name + '|' + (Get-Sha $_.FullName) }
}
function Assert-GameClosed {
    if (Get-Process | Where-Object ProcessName -Match '^Bannerlord|^TaleWorlds\.MountAndBlade\.Launcher|^DedicatedCustomServer|^CrashUploader') {
        throw 'Close the Bannerlord game, launcher and dedicated server before updating.'
    }
}

$client = 'CoopSpectator/bin/Win64_Shipping_Client/CoopSpectator.dll'
$server = 'CoopSpectatorDedicated/bin/Win64_Shipping_Server/CoopSpectator.dll'
$targets = @(
    @{ Path = Join-Path $GameRoot "Modules/$client"; Candidate = $result.ClientOutput; Previous = $PreviousClientHash },
    @{ Path = Join-Path $repo "Module/$client"; Candidate = $result.ClientOutput; Previous = $PreviousClientHash },
    @{ Path = Join-Path $DedicatedRoot "Modules/$server"; Candidate = $result.DedicatedOutput; Previous = $PreviousDedicatedHash },
    @{ Path = Join-Path $DedicatedRoot 'Modules/CoopSpectatorDedicated/bin/Win64_Shipping_Client/CoopSpectator.dll'; Candidate = $result.DedicatedOutput; Previous = $PreviousDedicatedHash },
    @{ Path = Join-Path $repo "Module/$server"; Candidate = $result.DedicatedOutput; Previous = $PreviousDedicatedHash }
)

Assert-GameClosed
foreach ($entry in $targets) {
    if ((Get-Sha $entry.Candidate.Path) -ne $entry.Candidate.Sha256 -or
        (Get-Sha $entry.Path) -ne $entry.Previous) {
        throw ('Unexpected candidate or installed file: ' + $entry.Path)
    }
}
$saves = @(Read-SaveHashes)
$transaction = [Guid]::NewGuid().ToString('N')
$changed = [Collections.Generic.List[hashtable]]::new()
try {
    foreach ($entry in $targets) {
        Assert-GameClosed
        $staged = $entry.Path + '.' + $transaction + '.staged'
        $entry.Backup = $entry.Path + '.' + $transaction + '.backup'
        if ((Get-Sha $entry.Path) -ne $entry.Previous) { throw ('Installed file changed: ' + $entry.Path) }
        [IO.File]::Copy($entry.Candidate.Path, $staged)
        try {
            if ((Get-Sha $staged) -ne $entry.Candidate.Sha256) { throw ('Staged file changed: ' + $entry.Path) }
            [IO.File]::Replace($staged, $entry.Path, $entry.Backup)
            $changed.Add($entry)
        }
        finally { if ([IO.File]::Exists($staged)) { [IO.File]::Delete($staged) } }
        if ((Get-Sha $entry.Path) -ne $entry.Candidate.Sha256 -or (Get-Sha $entry.Backup) -ne $entry.Previous) {
            throw ('Install or backup verification failed: ' + $entry.Path)
        }
    }
    if (Compare-Object $saves @(Read-SaveHashes)) { throw 'The save inventory changed during the update.' }
}
catch {
    foreach ($entry in $changed) { [IO.File]::Replace($entry.Backup, $entry.Path, [NullString]::Value) }
    throw
}
foreach ($entry in $changed) { [IO.File]::Delete($entry.Backup) }

[pscustomobject]@{
    RunId = $result.RunId
    Client = $result.ClientOutput.Sha256
    Dedicated = $result.DedicatedOutput.Sha256
    InstalledFiles = $changed.Count
    SavesVerified = $saves.Count
}
