[CmdletBinding()]
param([Parameter(Mandatory)][uri]$BaseUri,[ValidateRange(1,60)][int]$TimeoutSeconds = 10)

$ErrorActionPreference = 'Stop'
if ($BaseUri.Scheme -ne 'https' -and $BaseUri.Host -notin @('localhost','127.0.0.1','::1')) { throw 'Non-local health checks require HTTPS.' }
$health = [uri]::new($BaseUri, '/health')
$response = Invoke-WebRequest -Uri $health -UseBasicParsing -TimeoutSec $TimeoutSeconds
if ($response.StatusCode -ne 200) { throw "Health check returned HTTP $($response.StatusCode)." }
Write-Output "PHARMACORE_HEALTH=PASS status=$($response.StatusCode) uri=$health"
