[CmdletBinding(SupportsShouldProcess)]
param([string]$ProjectPath = (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\PharmaCore.Api.csproj'))

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_MIGRATION_CONNECTION_STRING)) { throw 'Inject PHARMACORE_MIGRATION_CONNECTION_STRING from the deployment secret store.' }
$project = [IO.Path]::GetFullPath($ProjectPath)
if (-not (Test-Path -LiteralPath $project)) { throw 'Migration project was not found.' }
if ($PSCmdlet.ShouldProcess('configured PharmaCore PostgreSQL database', 'apply forward EF Core migrations')) {
    dotnet ef database update --project $project --startup-project $project
    if ($LASTEXITCODE -ne 0) { throw 'EF Core migration deployment failed.' }
}
