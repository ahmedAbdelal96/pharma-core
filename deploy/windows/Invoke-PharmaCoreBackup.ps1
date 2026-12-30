[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'), [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'))

# Scheduled-backup entry point. Records backup-status.json / backup-runs.log.
# A run is only recorded as Succeeded when the backup script reported PASS
# with a path and SHA-256 that still match the file on disk; anything else is
# recorded as Failed with a stable error code. Secrets are never logged.

$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
$statusPath = Join-Path $dataRoot 'backup-status.json'
$logPath = Join-Path $dataRoot 'backup-runs.log'
$started = [DateTimeOffset]::UtcNow
$status = [ordered]@{ State = 'Failed'; StartedAtUtc = $started; FinishedAtUtc = $null; BackupPath = $null; Sha256 = $null; OffsitePath = $null; ErrorCode = 'BACKUP_FAILED' }
$connectionText = $null
try {
    $policy = Get-Content -LiteralPath (Join-Path $dataRoot 'backup-policy.json') -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace([string]$policy.BackupDirectory)) { throw 'BACKUP_POLICY_DIRECTORY_MISSING' }
    $retentionDays = 30
    if ($null -ne $policy.RetentionDays) { $retentionDays = [int]$policy.RetentionDays }
    if ($retentionDays -lt 1 -or $retentionDays -gt 3650) { throw 'BACKUP_POLICY_RETENTION_INVALID' }
    $minimumKeepValid = 2
    if ($null -ne $policy.MinimumKeepValid) { $minimumKeepValid = [int]$policy.MinimumKeepValid }
    if ($minimumKeepValid -lt 1 -or $minimumKeepValid -gt 30) { throw 'BACKUP_POLICY_KEEP_INVALID' }
    $offsiteDirectory = [string]$policy.OffsiteDirectory
    $offsiteRetentionDays = 0
    if ($null -ne $policy.OffsiteRetentionDays) { $offsiteRetentionDays = [int]$policy.OffsiteRetentionDays }
    $allowSameVolumeOffsite = [bool]$policy.AllowSameVolumeOffsite

    $encrypted = (Get-Content -LiteralPath (Join-Path $dataRoot 'backup.connection.dpapi') -Raw).Trim()
    $secure = ConvertTo-SecureString -String $encrypted
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secure.Dispose() }
    $env:PHARMACORE_BACKUP_CONNECTION_STRING = $connectionText

    $active = (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
    if ([IO.Path]::IsPathRooted($active) -or $active -match '(^|[\\/])\.\.([\\/]|$)') { throw 'ACTIVE_RELEASE_INVALID' }
    $backupScript = Join-Path (Join-Path (Join-Path $InstallDirectory $active) 'ops') 'Backup-Postgres.ps1'
    if (-not (Test-Path -LiteralPath $backupScript -PathType Leaf)) { throw 'BACKUP_SCRIPT_MISSING' }

    $backupArgs = @{
        OutputDirectory = [string]$policy.BackupDirectory
        RetentionDays = $retentionDays
        MinimumKeepValid = $minimumKeepValid
    }
    if (-not [string]::IsNullOrWhiteSpace($offsiteDirectory)) {
        $backupArgs.OffsiteDirectory = $offsiteDirectory
        $backupArgs.OffsiteRetentionDays = $offsiteRetentionDays
        if ($allowSameVolumeOffsite) { $backupArgs.AllowSameVolumeOffsite = $true }
    }
    $output = & $backupScript @backupArgs 2>&1
    $lines = @($output | ForEach-Object { [string]$_ })
    $line = @($lines | Where-Object { $_ -like 'BACKUP=PASS *' } | Select-Object -Last 1)
    if ($line.Count -ne 1) {
        $failLine = @($lines | Where-Object { $_ -like 'BACKUP=FAIL *' } | Select-Object -Last 1)
        if ($failLine.Count -eq 1) {
            $codeMatch = [regex]::Match($failLine[0], 'code=([A-Z0-9_]+)')
            if ($codeMatch.Success) { throw $codeMatch.Groups[1].Value }
        }
        throw 'BACKUP_RESULT_MISSING'
    }
    $pathMatch = [regex]::Match($line[0], 'path=(.*?) bytes=')
    $hashMatch = [regex]::Match($line[0], 'sha256=([0-9A-Fa-f]{64})')
    if (-not $pathMatch.Success -or -not $hashMatch.Success) { throw 'BACKUP_RESULT_INCOMPLETE' }
    $backupPath = $pathMatch.Groups[1].Value
    $reportedHash = $hashMatch.Groups[1].Value.ToUpperInvariant()
    if (-not (Test-Path -LiteralPath $backupPath -PathType Leaf)) { throw 'BACKUP_RESULT_FILE_MISSING' }
    $actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $backupPath).Hash
    if ($actualHash -ne $reportedHash) { throw 'BACKUP_RESULT_CHECKSUM_MISMATCH' }
    $offsiteMatch = [regex]::Match($line[0], 'offsite=(.*?) retention_days=')
    if (-not [string]::IsNullOrWhiteSpace($offsiteDirectory)) {
        if (-not $offsiteMatch.Success -or $offsiteMatch.Groups[1].Value -eq 'none') { throw 'BACKUP_OFFSITE_RESULT_MISSING' }
        $offsitePath = $offsiteMatch.Groups[1].Value
        if (-not (Test-Path -LiteralPath $offsitePath -PathType Leaf)) { throw 'BACKUP_OFFSITE_FILE_MISSING' }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $offsitePath).Hash -ne $reportedHash) { throw 'BACKUP_OFFSITE_CHECKSUM_MISMATCH' }
        $status.OffsitePath = $offsitePath
    }
    $status.State = 'Succeeded'
    $status.BackupPath = $backupPath
    $status.Sha256 = $reportedHash
    $status.ErrorCode = $null
    Add-Content -LiteralPath $logPath -Value ("{0:u} {1}" -f [DateTime]::UtcNow, $line[0])
} catch {
    $message = [string]$_.Exception.Message
    $code = if ($message -match '^[A-Z][A-Z0-9_]{2,}$') { $message } else { $_.Exception.GetType().Name }
    $status.ErrorCode = $code
    try { Add-Content -LiteralPath $logPath -Value ("{0:u} FAILED code={1}" -f [DateTime]::UtcNow, $code) } catch { }
    throw
} finally {
    $env:PHARMACORE_BACKUP_CONNECTION_STRING = $null
    $connectionText = $null
    $status.FinishedAtUtc = [DateTimeOffset]::UtcNow
    $statusTemp = "$statusPath.tmp"
    $status | ConvertTo-Json | Set-Content -LiteralPath $statusTemp -Encoding utf8
    Move-Item -LiteralPath $statusTemp -Destination $statusPath -Force
}
