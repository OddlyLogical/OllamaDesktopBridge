$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $stage = Join-Path 'artifacts' ('package-' + [guid]::NewGuid().ToString('N'))
    $server = Join-Path $stage 'server'
    dotnet publish src/OllamaDesktopBridge -c Release --no-self-contained -o $server
    if ($LASTEXITCODE -ne 0) { throw 'Bridge publish failed.' }
    Copy-Item -LiteralPath 'plugin.json', 'mcp.json', 'README.md' -Destination $stage
    $zip = Join-Path 'artifacts' 'OllamaDesktopBridge.zip'
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
    (Resolve-Path -LiteralPath $zip).Path
} finally {
    Pop-Location
}
