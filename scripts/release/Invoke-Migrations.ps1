[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\PharmaCore.Api.csproj'),
    [string]$MigrationScriptPath
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_MIGRATION_CONNECTION_STRING)) { throw 'Inject PHARMACORE_MIGRATION_CONNECTION_STRING from the deployment secret store.' }
$project = [IO.Path]::GetFullPath($ProjectPath)
if (-not $MigrationScriptPath -and -not (Test-Path -LiteralPath $project)) { throw 'Migration project was not found.' }
if ($PSCmdlet.ShouldProcess('configured PharmaCore PostgreSQL database', 'apply forward EF Core migrations')) {
    if ($MigrationScriptPath) {
        $sql = [IO.Path]::GetFullPath($MigrationScriptPath)
        if (-not (Test-Path -LiteralPath $sql -PathType Leaf)) { throw 'Packaged EF migration script was not found.' }
        . (Join-Path $PSScriptRoot 'Postgres-Connection.ps1')
        $connection = Get-PharmaCorePostgresConnectionInfo $env:PHARMACORE_MIGRATION_CONNECTION_STRING
        $psqlPath = Find-PharmaCorePostgresTool 'psql'
        $old = @{}; foreach ($name in @('PGHOST','PGPORT','PGUSER','PGDATABASE','PGPASSWORD')) { $old[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
        try {
            $env:PGHOST = $connection.Host; $env:PGPORT = [string]$connection.Port; $env:PGUSER = $connection.Username; $env:PGDATABASE = $connection.Database; $env:PGPASSWORD = $connection.Password
            $serverVersion = & $psqlPath --no-password --tuples-only --no-align --command "select current_setting('server_version_num')::integer / 10000"
            if ($LASTEXITCODE -ne 0) { throw 'Could not verify the migration target PostgreSQL identity.' }
            $serverMajor = [int]$serverVersion.Trim()
            $clientMajor = [int]((& $psqlPath --version | Select-String -Pattern '\d+\.\d+' -AllMatches).Matches[0].Value.Split('.')[0])
            if ($clientMajor -ne $serverMajor) { $psqlPath = Find-PharmaCorePostgresTool 'psql' $serverMajor }
            & $psqlPath --no-password --set=ON_ERROR_STOP=1 --file $sql
            if ($LASTEXITCODE -ne 0) { throw 'Packaged forward migration failed.' }
        } finally { foreach ($name in $old.Keys) { [Environment]::SetEnvironmentVariable($name,$old[$name],'Process') } }
    } else {
        dotnet ef database update --project $project --startup-project $project
        if ($LASTEXITCODE -ne 0) { throw 'EF Core migration deployment failed.' }
    }
}
