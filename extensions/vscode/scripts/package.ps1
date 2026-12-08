
param(
    [Parameter(Mandatory)]
    [ValidateSet('win32-x64', 'win32-arm64', 'linux-x64', 'linux-arm64', 'darwin-x64', 'darwin-arm64')]
    [string]$Target,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$extension = Split-Path -Parent $PSScriptRoot
$arguments = @('--prefix', $extension, 'run', 'package', '--', '--target', $Target)
if ($SkipTests) {
    $arguments += '--skip-tests'
}
$npm = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
& $npm @arguments
exit $LASTEXITCODE
