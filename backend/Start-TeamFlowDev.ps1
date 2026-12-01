[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9-]+$')][string] $FirebaseProjectId,
    [ValidatePattern('^[a-zA-Z][a-zA-Z0-9_]{0,63}$')][string] $Database = 'teamflow_dev',
    [ValidatePattern('^[a-zA-Z][a-zA-Z0-9_]{0,31}$')][string] $DatabaseUser = 'teamflow_user'
)

$ErrorActionPreference = 'Stop'
$dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
if ($dotnet) {
    $dotnetPath = $dotnet.Source
} else {
    $dotnetPath = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
}
if (!(Test-Path -LiteralPath $dotnetPath)) { throw 'Install the .NET 10 SDK first.' }

$listeners = @(Get-NetTCPConnection -LocalPort 7237 -State Listen -ErrorAction SilentlyContinue)
if ($listeners.Count) {
    $listenerIds = ($listeners.OwningProcess | Sort-Object -Unique) -join ', '
    throw "HTTPS port 7237 is already in use (PID $listenerIds). Stop the existing API in its own terminal with Ctrl+C, then retry."
}

$keys = @('ConnectionStrings__TaskBoard', 'MYSQLCONNSTR_TaskBoard', 'CUSTOMCONNSTR_TaskBoard',
    'SQLCONNSTR_TaskBoard', 'SQLAZURECONNSTR_TaskBoard', 'DOTNET_ConnectionStrings__TaskBoard',
    'ASPNETCORE_ConnectionStrings__TaskBoard', 'Firebase__ProjectId', 'Firestore__Disabled')
$previous = @{}
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }

if ($Database -ieq 'team_task_board' -or $DatabaseUser -ieq 'root') { throw 'Use a dedicated TeamFlow development database and account.' }
$password = Read-Host "Current password for $DatabaseUser" -AsSecureString
$connection = New-Object System.Data.Common.DbConnectionStringBuilder
try {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $null, 'Process') }
    $connection.set_Item('Server', 'localhost')
    $connection.set_Item('Port', 3306)
    $connection.set_Item('Database', $Database)
    $connection.set_Item('User ID', $DatabaseUser)
    $connection.set_Item('Password', [System.Net.NetworkCredential]::new('', $password).Password)
    $env:ConnectionStrings__TaskBoard = $connection.get_ConnectionString()
    $connection.Clear()
    $env:Firebase__ProjectId = $FirebaseProjectId
    $env:Firestore__Disabled = 'true'

    & $dotnetPath run --project (Join-Path $PSScriptRoot 'TeamTaskBoard.Api.csproj') -c Release --launch-profile https
    if ($LASTEXITCODE) { throw 'API startup failed.' }
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process') }
    $connection.Clear()
    $password.Dispose()
}
