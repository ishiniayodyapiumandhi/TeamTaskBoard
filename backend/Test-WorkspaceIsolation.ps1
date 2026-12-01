#Requires -Version 7
param([Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $WorkspaceName)

$ErrorActionPreference = 'Stop'
$owner = Read-Host 'Workspace owner Firebase ID token' -AsSecureString
$other = Read-Host 'Different Firebase account ID token' -AsSecureString
$baseUrl = 'https://localhost:7237/api/workspaces'

function Assert-WorkspaceRead($Path, [securestring] $Token, [int] $Expected) {
    $response = Invoke-WebRequest -Uri "$baseUrl$Path" -Authentication Bearer -Token $Token -SkipHttpErrorCheck
    if ($response.StatusCode -ne $Expected) {
        throw "GET /api/workspaces${Path}: expected $Expected, got $($response.StatusCode)."
    }
    if ($Expected -eq 200) { $response.Content | ConvertFrom-Json }
}

try {
    $matchesByName = @(Assert-WorkspaceRead '' $owner 200 | Where-Object { $_.name -ceq $WorkspaceName })
    if ($matchesByName.Count -ne 1) {
        throw 'Expected exactly one workspace with that name in the first account list. Use a uniquely named test workspace.'
    }
    $workspaceId = [int]$matchesByName[0].id
    Write-Output "Testing workspace ID $workspaceId resolved from the workspace API."
    $workspace = Assert-WorkspaceRead "/$WorkspaceId" $owner 200
    if ($workspace.role -ne 'Owner') { throw 'The first account does not own this workspace.' }
    $otherWorkspaces = @(Assert-WorkspaceRead '' $other 200)
    if ($WorkspaceId -in $otherWorkspaces.id) { throw 'Workspace leaked into the second account list.' }
    foreach ($path in "/$WorkspaceId", "/$WorkspaceId/members", "/$WorkspaceId/projects") {
        $null = Assert-WorkspaceRead $path $owner 200
        $null = Assert-WorkspaceRead $path $other 404
    }
    Write-Output 'PASS: Owner can read workspace data; second account cannot list or read it.'
} finally {
    $owner.Dispose()
    $other.Dispose()
}
