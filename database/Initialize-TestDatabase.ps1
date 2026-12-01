#Requires -Version 7
param(
    [Parameter(Mandatory)][string] $AdminUser,
    [string] $MySqlHost = 'localhost',
    [int] $Port = 3306
)

$ErrorActionPreference = 'Stop'
$schema = & (Join-Path $PSScriptRoot 'New-TeamFlowInstallSql.ps1') -Database team_task_board_test
$tables = $schema -join [Environment]::NewLine
$sql = @"
$tables
CREATE USER 'team_task_board_test_runner'@'localhost' IDENTIFIED BY RANDOM PASSWORD;
GRANT SELECT, INSERT, UPDATE ON team_task_board_test.* TO 'team_task_board_test_runner'@'localhost';
"@

& mysql.exe --no-defaults --host=$MySqlHost --port=$Port --user=$AdminUser --password --execute=$sql
if ($LASTEXITCODE -ne 0) {
    throw 'MySQL setup failed or was partially applied. Inspect only the test database before retrying.'
}
