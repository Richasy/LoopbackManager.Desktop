param([switch]$Fix)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    [string[]]$verify = if ($Fix) { @() } else { @('--verify-no-changes') }
    $projects = @(
        'src\LoopbackManager.Shell\LoopbackManager.Shell.csproj',
        'tests\LoopbackManager.Shell.Tests\LoopbackManager.Shell.Tests.csproj'
    )

    foreach ($relativePath in $projects) {
        $project = Join-Path $repository $relativePath
        & dotnet format $project --no-restore --severity info @verify
        if ($LASTEXITCODE -ne 0) {
            throw "Code style does not match .editorconfig: $relativePath"
        }
    }
}
finally {
    Pop-Location
}
