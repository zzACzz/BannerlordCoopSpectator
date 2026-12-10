<#
Local build agent for Claude. Start it once in Windows PowerShell 5.1:

    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Claude-BuildAgent.ps1

It waits for work\claude-build\request.json and runs only the allow-listed
steps below. Every build is compile-only: nothing is deployed to the game or
the dedicated server. Close the window to stop it.

Request:  { "Id": "b1", "Steps": ["compile", "test:Test-NavalResourceAdapter.ps1"] }
Result:   work\claude-build\<Id>\result.json plus one log per step.
#>
param(
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$DedicatedRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = Split-Path -Parent $PSScriptRoot
$root = Join-Path $repo 'work\claude-build'
[void][IO.Directory]::CreateDirectory($root)
$request = Join-Path $root 'request.json'

function Invoke-Step([string]$Executable, [string[]]$Arguments, [string]$Log) {
    $quoted = ($Arguments | ForEach-Object { if ($_ -match '[\s&()]') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $process = Start-Process -FilePath $Executable -ArgumentList $quoted -WorkingDirectory $repo -NoNewWindow -Wait -PassThru `
        -RedirectStandardOutput $Log -RedirectStandardError ($Log + '.err')
    return $process.ExitCode
}

Write-Host "Claude build agent is waiting for requests in $root"
Write-Host 'Compile-only: nothing is installed into the game. Close this window to stop.'
while ($true) {
    if (-not [IO.File]::Exists($request)) { Start-Sleep -Seconds 2; continue }
    $result = [ordered]@{ Id = ''; Started = (Get-Date).ToString('o'); Steps = @(); Error = '' }
    $run = $root
    try {
        Start-Sleep -Milliseconds 300
        $json = Get-Content -LiteralPath $request -Raw | ConvertFrom-Json
        Remove-Item -LiteralPath $request -Force
        if ([string]$json.Id -notmatch '^[A-Za-z0-9_-]{1,40}$') { throw 'Invalid request id.' }
        $result.Id = [string]$json.Id
        $run = Join-Path $root $result.Id
        [void][IO.Directory]::CreateDirectory($run)
        $out = Join-Path $run 'out'
        $clientBin = Join-Path $out 'projects\CoopSpectator\bin'
        $dedicatedBin = Join-Path $out 'projects\CoopSpectatorDedicated\bin'
        $common = @('--configuration', 'Release', '--nologo', '--property:CoopCompileOnly=true',
            ('--property:CoopCompileOutputRoot=' + $out), ('--property:BannerlordRootDir=' + $GameRoot),
            ('--property:DedicatedServerRootDir=' + $DedicatedRoot))
        foreach ($step in @($json.Steps)) {
            $name = [string]$step
            Write-Host ((Get-Date).ToString('HH:mm:ss') + ' ' + $result.Id + ': ' + $name)
            if ($name -eq 'compile') {
                $client = Invoke-Step 'dotnet.exe' (@('build', (Join-Path $repo 'CoopSpectator.csproj')) + $common + @('--property:BuildDedicatedServerModule=false')) (Join-Path $run 'client.log')
                $result.Steps += [ordered]@{ Step = 'compile-client'; ExitCode = $client }
                $dedicated = Invoke-Step 'dotnet.exe' (@('build', (Join-Path $repo 'DedicatedServer\CoopSpectatorDedicated.csproj')) + $common + @('--property:UseDedicatedServerRefs=true')) (Join-Path $run 'dedicated.log')
                $result.Steps += [ordered]@{ Step = 'compile-dedicated'; ExitCode = $dedicated }
                foreach ($pair in @(@('ClientSha256', $clientBin), @('DedicatedSha256', $dedicatedBin))) {
                    $dll = Join-Path $pair[1] 'CoopSpectator.dll'
                    $result[$pair[0]] = if ([IO.File]::Exists($dll)) { (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash } else { '' }
                }
            }
            elseif ($name -match '^test:(Test-[A-Za-z0-9]+\.ps1)$') {
                $script = Join-Path $PSScriptRoot $Matches[1]
                if (-not [IO.File]::Exists($script)) { throw ('Unknown test script: ' + $Matches[1]) }
                $code = Invoke-Step 'powershell.exe' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $script, '-CandidateDirectory', $clientBin) (Join-Path $run ($Matches[1] + '.log'))
                $result.Steps += [ordered]@{ Step = $name; ExitCode = $code }
            }
            else { throw ('Unsupported step: ' + $name) }
        }
    }
    catch { $result.Error = $_.Exception.Message; Write-Host ('ERROR: ' + $result.Error) }
    $result.Finished = (Get-Date).ToString('o')
    [IO.File]::WriteAllText((Join-Path $run 'result.json'), ($result | ConvertTo-Json -Depth 5))
    Write-Host ((Get-Date).ToString('HH:mm:ss') + ' done')
}
