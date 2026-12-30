function Get-PharmaCorePostgresConnectionInfo([string]$ConnectionString) {
    if ([string]::IsNullOrWhiteSpace($ConnectionString)) { throw 'PostgreSQL connection string is missing.' }
    $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
    # PowerShell resolves ConnectionString as the builder's dictionary indexer
    # in some hosts, producing a single `ConnectionString` key instead of
    # parsing the input. Invoke the .NET property setter explicitly so both
    # Windows PowerShell and PowerShell 7 see the same parsed fields.
    $connectionStringProperty = $builder.GetType().GetProperty('ConnectionString')
    $connectionStringProperty.SetValue($builder, $ConnectionString, $null)
    $values = @{}
    foreach ($key in $builder.Keys) { $values[([string]$key).ToLowerInvariant()] = [string]$builder[$key] }
    $hostName = if ($values.ContainsKey('host')) {$values.host} elseif ($values.ContainsKey('server')) {$values.server} else {''}
    $database = if ($values.ContainsKey('database')) {$values.database} elseif ($values.ContainsKey('initial catalog')) {$values['initial catalog']} else {''}
    $username = if ($values.ContainsKey('username')) {$values.username} elseif ($values.ContainsKey('user id')) {$values['user id']} elseif ($values.ContainsKey('userid')) {$values.userid} else {''}
    $port = if ($values.ContainsKey('port')) {[int]$values.port} else {5432}
    $password = if ($values.ContainsKey('password')) {$values.password} else {''}
    if (-not $hostName -or -not $database -or -not $username) { throw 'PostgreSQL connection requires Host, Database and Username.' }
    [pscustomobject]@{ Host=$hostName; Port=$port; Database=$database; Username=$username; Password=$password; Values=$values }
}

function Find-PharmaCorePostgresTool([string]$Name,[int]$Major = 0) {
    $command = Get-Command ($Name + '.exe') -ErrorAction SilentlyContinue
    if (-not $command) { $command = Get-Command $Name -ErrorAction SilentlyContinue }
    if ($command -and $Major -eq 0) { return $command.Source }
    $majors = if ($Major) {@($Major)} else {@(18,17)}
    foreach ($version in $majors) {
        $path = Join-Path "C:\Program Files\PostgreSQL\$version\bin" ($Name + '.exe')
        if (Test-Path -LiteralPath $path) { return $path }
    }
    throw "PostgreSQL client tool $Name.exe is required. Install PostgreSQL 17 command-line tools."
}

# Runs one scalar query through psql. The password travels only through the
# PGPASSWORD environment variable (cleared afterwards), never on the command
# line or in output. This deliberately avoids loading the application's
# Npgsql.dll into PowerShell: that assembly targets the application's .NET
# version, which need not match the PowerShell host's runtime, so Add-Type
# can silently fail to expose its types on a correctly installed machine.
function Invoke-PharmaCorePsqlScalar($Info, [string]$Database, [string]$Sql) {
    $psql = Find-PharmaCorePostgresTool 'psql'
    $previous = $env:PGPASSWORD
    $env:PGPASSWORD = $Info.Password
    try {
        $output = & $psql --host $Info.Host --port $Info.Port --username $Info.Username --dbname $Database --no-password --tuples-only --no-align --set ON_ERROR_STOP=1 --command $Sql 2>$null
        if ($LASTEXITCODE -ne 0) { throw 'POSTGRES_QUERY_FAILED' }
        return ([string]($output | Select-Object -First 1)).Trim()
    } finally { $env:PGPASSWORD = $previous }
}
