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
    if ($command -and $Major -eq 0) { return $command.Source }
    $majors = if ($Major) {@($Major)} else {@(18,17)}
    foreach ($version in $majors) {
        $path = Join-Path "C:\Program Files\PostgreSQL\$version\bin" ($Name + '.exe')
        if (Test-Path -LiteralPath $path) { return $path }
    }
    throw "PostgreSQL client tool $Name.exe is required. Install PostgreSQL 17 command-line tools."
}
