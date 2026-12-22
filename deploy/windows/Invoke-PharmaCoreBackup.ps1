[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),[string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'))

$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
$statusPath = Join-Path $dataRoot 'backup-status.json'
$logPath = Join-Path $dataRoot 'backup-runs.log'
$started = [DateTimeOffset]::UtcNow
$status = [ordered]@{ State = 'Failed'; StartedAtUtc = $started; FinishedAtUtc = $null; BackupPath = $null; Sha256 = $null; ErrorCode = 'BACKUP_FAILED' }
try {
    $policy = Get-Content -LiteralPath (Join-Path $dataRoot 'backup-policy.json') -Raw | ConvertFrom-Json
    $encrypted = (Get-Content -LiteralPath (Join-Path $dataRoot 'backup.connection.dpapi') -Raw).Trim()
    $secure = ConvertTo-SecureString -String $encrypted
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secure.Dispose() }
    $env:PHARMACORE_BACKUP_CONNECTION_STRING = $connectionText
    $active = (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
    $backupScript = Join-Path (Join-Path (Join-Path $InstallDirectory $active) 'ops') 'Backup-Postgres.ps1'
    $output = & $backupScript -OutputDirectory $policy.BackupDirectory -RetentionDays ([int]$policy.RetentionDays) 2>&1
    $line = @($output | ForEach-Object { [string]$_ } | Where-Object { $_ -like 'BACKUP=PASS *' } | Select-Object -Last 1)
    if ($line.Count -ne 1) { throw 'BACKUP_RESULT_MISSING' }
    $status.State = 'Succeeded'
    $pathMatch = [regex]::Match($line[0], 'path=(.*?) bytes=')
    if ($pathMatch.Success) { $status.BackupPath = $pathMatch.Groups[1].Value }
    $hashMatch = [regex]::Match($line[0], 'sha256=([0-9A-F]{64})')
    if ($hashMatch.Success) { $status.Sha256 = $hashMatch.Groups[1].Value }
    $status.ErrorCode = $null
    Add-Content -LiteralPath $logPath -Value ("{0:u} {1}" -f [DateTime]::UtcNow, $line[0])
} catch {
    Add-Content -LiteralPath $logPath -Value ("{0:u} FAILED code={1}" -f [DateTime]::UtcNow, $_.Exception.GetType().Name)
    throw
} finally {
    $env:PHARMACORE_BACKUP_CONNECTION_STRING = $null
    $connectionText = $null
    $status.FinishedAtUtc = [DateTimeOffset]::UtcNow
    $status | ConvertTo-Json | Set-Content -LiteralPath $statusPath -Encoding utf8
}
