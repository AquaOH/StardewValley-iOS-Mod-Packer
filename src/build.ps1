param([string]$Python = "python", [ValidateSet('all','windows','macos','linux')][string]$Platform = 'windows')
$ErrorActionPreference = 'Stop'
& $Python (Join-Path $PSScriptRoot 'release.py') $Platform
if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
