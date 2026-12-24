<#
.SYNOPSIS
    Sets up your own XDK installer for builds. The files stay in a Docker volume on this computer.
.EXAMPLE
    .\setup-xdk.ps1 C:\Downloads\XDKSetupXenon21256.17.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Installer
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Installer -PathType Leaf)) {
    throw "Not found: $Installer"
}

$installerPath = (Resolve-Path -LiteralPath $Installer).ProviderPath
$name = Split-Path -Leaf $installerPath

$volume = $env:XBOX360_XDK_VOLUME
if (-not $volume) {
    $volume = 'xbox360-xdk'
}

# A release names its finished image in image.txt. In a clone of the repo there is no such file, so the image is built.
$imageFile = Join-Path $PSScriptRoot 'image.txt'
if (Test-Path -LiteralPath $imageFile) {
    $published = (Get-Content -LiteralPath $imageFile -TotalCount 1).Trim()
    Write-Host '[1/2] Downloading the image (more than 1 GB the first time) ...'
    & docker pull $published
    if ($LASTEXITCODE -ne 0) {
        throw "Downloading the image failed with exit code $LASTEXITCODE."
    }

    & docker tag $published xbox360-build
    if ($LASTEXITCODE -ne 0) {
        throw "Naming the image failed with exit code $LASTEXITCODE."
    }
} else {
    Write-Host '[1/2] Building the image (a few minutes the first time) ...'
    $commit = ''
    if ((Test-Path -LiteralPath (Join-Path $PSScriptRoot '.git')) -and (Get-Command git -ErrorAction SilentlyContinue)) {
        $commit = & git -C $PSScriptRoot describe --always --dirty --abbrev=40 --exclude '*'
        if ($LASTEXITCODE -ne 0) {
            Write-Host 'Without the commit in its version, because git cannot tell it.'
        }
    }

    & docker build --target runtime --tag xbox360-build --build-arg "COMMIT=$commit" $PSScriptRoot
    if ($LASTEXITCODE -ne 0) {
        throw "Building the image failed with exit code $LASTEXITCODE."
    }
}

# The container only sees a pipe, so it is told when a terminal shows its output.
$color = @()
if (-not $env:NO_COLOR -and -not [Console]::IsOutputRedirected) {
    $color = '--env', 'XBOX360_BUILD_COLOR=1'
}

Write-Host "[2/2] Setting up the XDK in the Docker volume '$volume' ..."
& docker run --rm @color --mount "type=bind,source=$installerPath,target=/installer/$name,readonly" --volume "${volume}:/xdk" xbox360-build install-xdk "/installer/$name" /xdk

exit $LASTEXITCODE
