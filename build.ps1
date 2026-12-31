[CmdletBinding()]
param(
    [ValidateSet("Build", "Run", "Check", "CheckUI", "Publish")]
    [string] $Action = "Build",
    [ValidateSet("win-x64", "osx-arm64", "osx-x64", "linux-x64")]
    [string] $Runtime
)

$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) {
    $dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $version = & $dotnet --version
    if ($LASTEXITCODE -or [int]($version.Split('.')[0]) -lt 10) { throw '.NET SDK 10 or later is required.' }
    switch ($Action) {
        Build { & $dotnet build CompareRevisions.slnx -c Release }
        Run { & $dotnet run --project src/CompareRevisions -c Release }
        Check { & $dotnet run --project tests/CompareRevisions.Checks -c Release }
        CheckUI { & $dotnet run --project tests/CompareRevisions.UiChecks -c Release -- artifacts/ui }
        Publish {
            $parameters = @('build/package.py')
            if ($Runtime) { $parameters += @('--rid', $Runtime) }
            & python @parameters
        }
    }
    if ($LASTEXITCODE -ne 0) { throw "$Action failed with exit code $LASTEXITCODE." }
}
finally { Pop-Location }
