[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[a-zA-Z][a-zA-Z0-9_]{0,63}$')]
    [string] $Database
)

$ErrorActionPreference = 'Stop'
if ($Database.ToLowerInvariant() -in @('team_task_board', 'mysql', 'information_schema', 'performance_schema', 'sys')) {
    throw 'Choose a new TeamFlow database name.'
}
$files = @(
    'schema.sql',
    'migrations/0001_workspaces.sql',
    'migrations/0002_workspace_invitations.sql',
    'migrations/0003_task_versions.sql',
    'migrations/0004_task_comments.sql',
    'migrations/0005_task_communication.sql',
    'migrations/0007_deadline_reminders.sql'
)
$sections = foreach ($file in $files) {
    $sql = Get-Content -LiteralPath (Join-Path $PSScriptRoot $file) -Raw
    $target = '(?im)^\s*USE\s+(teamflow_dev|team_task_board)\s*;'
    if ([regex]::Matches($sql, $target).Count -ne 1 -or
        [regex]::Matches($sql, '(?im)^\s*(USE|CREATE\s+DATABASE|DROP\s+DATABASE)\b').Count -ne 1) {
        throw "Unexpected database directive in $file."
    }
    "-- Source: $file"
    ($sql -replace $target, '').Trim()
}
$quoted = '`' + $Database + '`'
"CREATE DATABASE $quoted;"
"USE $quoted;"
$sections
