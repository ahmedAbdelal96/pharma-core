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
        $candidates = @((Join-Path $PSScriptRoot '..\api'),(Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Release\net10.0'),(Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Debug\net10.0'))
        $npgsqlPath = $candidates | ForEach-Object { Join-Path $_ 'Npgsql.dll' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $npgsqlPath) { throw 'Npgsql is required to parse the migration target safely.' }
        Add-Type -Path ([IO.Path]::GetFullPath($npgsqlPath))
        $connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($env:PHARMACORE_MIGRATION_CONNECTION_STRING)
        $probe = [Npgsql.NpgsqlConnection]::new($connection.ConnectionString); $probe.Open(); $serverMajor = [int]$probe.ServerVersion.Split('.')[0]; $probe.Dispose()
        $psql = Get-Command psql -ErrorAction SilentlyContinue
        if (-not $psql) { $candidate = "C:\Program Files\PostgreSQL\$serverMajor\bin\psql.exe"; if (Test-Path $candidate) { $psql = Get-Item $candidate } }
        if (-not $psql) { $psql = Get-Command psql -ErrorAction SilentlyContinue }
        if (-not $psql) { throw 'PostgreSQL 17 psql client is required to apply the packaged forward migration script.' }
        $psqlPath = if ($psql.Source) { $psql.Source } else { $psql.FullName }
        $major = [int]((& $psqlPath --version | Select-String -Pattern '\d+\.\d+' -AllMatches).Matches[0].Value.Split('.')[0])
        if ($major -ne $serverMajor) { throw 'psql major version does not match the PostgreSQL server.' }
        $old = @{}; foreach ($name in @('PGHOST','PGPORT','PGUSER','PGDATABASE','PGPASSWORD')) { $old[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
        try {
            $env:PGHOST = $connection.Host; $env:PGPORT = [string]$connection.Port; $env:PGUSER = $connection.Username; $env:PGDATABASE = $connection.Database; $env:PGPASSWORD = $connection.Password
            & $psqlPath --no-password --set=ON_ERROR_STOP=1 --file $sql
            if ($LASTEXITCODE -ne 0) { throw 'Packaged forward migration failed.' }
        } finally { foreach ($name in $old.Keys) { [Environment]::SetEnvironmentVariable($name,$old[$name],'Process') } }
    } else {
        dotnet ef database update --project $project --startup-project $project
        if ($LASTEXITCODE -ne 0) { throw 'EF Core migration deployment failed.' }
    }
}
