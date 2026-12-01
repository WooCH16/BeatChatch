[CmdletBinding()]
param(
    [ValidateSet('Update', 'Query', 'Path', 'Explain', 'Version')]
    [string]$Action = 'Update',
    [string]$Text,
    [string]$To
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$sourceRoot = Join-Path $projectRoot 'Assets/_Project/Scripts'
$outputRoot = Join-Path $projectRoot 'graphify-out'
$graphPath = Join-Path $outputRoot 'graph.json'
$command = Get-Command graphify -ErrorAction SilentlyContinue
$executable = if ($command) { $command.Source } else { Join-Path $env:USERPROFILE '.local/bin/graphify.exe' }
if (-not (Test-Path -LiteralPath $executable)) { throw 'Graphify CLI not found. Install: uv tool install graphifyy' }
if ($Action -in @('Query', 'Path', 'Explain') -and [string]::IsNullOrWhiteSpace($Text)) { throw '-Text is required.' }
if ($Action -eq 'Path' -and [string]::IsNullOrWhiteSpace($To)) { throw '-To is required for Path.' }
if ($Action -in @('Query', 'Path', 'Explain') -and -not (Test-Path -LiteralPath $graphPath)) { throw 'Build the graph first: ./Tools/Graphify.ps1 Update' }

$previousBackend = $env:GRAPHIFY_BACKEND
$previousQueryLog = $env:GRAPHIFY_QUERY_LOG_DISABLE
$previousEncoding = $env:PYTHONIOENCODING
try {
    $env:GRAPHIFY_BACKEND = 'none'
    $env:GRAPHIFY_QUERY_LOG_DISABLE = '1'
    $env:PYTHONIOENCODING = 'utf-8'
    switch ($Action) {
        'Update' {
            & $executable extract $sourceRoot --code-only --out $projectRoot
            if ($LASTEXITCODE -ne 0) { throw "Graph extraction failed with exit code $LASTEXITCODE" }
            & $executable cluster-only $projectRoot --no-label
        }
        'Query' { & $executable query $Text --graph $graphPath --budget 2000 }
        'Path' { & $executable path $Text $To --graph $graphPath }
        'Explain' { & $executable explain $Text --graph $graphPath }
        'Version' { & $executable --version }
    }
    if ($LASTEXITCODE -ne 0) { throw "Graphify failed with exit code $LASTEXITCODE" }
}
finally {
    $env:GRAPHIFY_BACKEND = $previousBackend
    $env:GRAPHIFY_QUERY_LOG_DISABLE = $previousQueryLog
    $env:PYTHONIOENCODING = $previousEncoding
}
