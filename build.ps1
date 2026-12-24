<#
.SYNOPSIS
    Builds an Xbox 360 solution in its own folder, with the tools in a container.
.DESCRIPTION
    Run setup-xdk.ps1 once before the first build.
.PARAMETER ProjectFolder
    The folder with the .sln file.
.PARAMETER Configuration
    What to build, Release_LTCG if not given.
.PARAMETER Solution
    Which solution, if the folder has several or it is in a folder below.
.PARAMETER IncludeDisabled
    Also build the projects that are switched off in this configuration.
.PARAMETER Rebuild
    Run every custom build command again, also those that are up to date.
.EXAMPLE
    .\build.ps1 C:\Projects\MyGame -Configuration Release
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Position = 0)]
    [string]$ProjectFolder,
    [string]$Configuration,
    [string]$Solution,
    [switch]$IncludeDisabled,
    [switch]$Rebuild,
    # The options as the Linux script has them, such as --configuration.
    [Parameter(ValueFromRemainingArguments)]
    [string[]]$Options
)

function Exit-WithError([string]$Message) {
    Write-Host "Error: $Message" -ForegroundColor Red
    exit 1
}

if (-not $ProjectFolder -or $ProjectFolder.StartsWith('-')) {
    Write-Host 'Usage: .\build.ps1 <project folder> [-Configuration <name>] [-Solution <file.sln>] [-IncludeDisabled] [-Rebuild]'
    Write-Host 'Run "Get-Help .\build.ps1 -Detailed" for more.'
    exit 1
}

if (-not (Test-Path -LiteralPath $ProjectFolder)) {
    Exit-WithError "Folder not found: $ProjectFolder"
}

if (-not (Test-Path -LiteralPath $ProjectFolder -PathType Container)) {
    Exit-WithError "Not a folder: $ProjectFolder. Give the folder that contains the .sln file."
}

$project = (Resolve-Path -LiteralPath $ProjectFolder).ProviderPath
$volume = $env:XBOX360_XDK_VOLUME
if (-not $volume) {
    $volume = 'xbox360-xdk'
}
$image = 'xbox360-build'

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Exit-WithError 'Docker is not installed. See https://docs.docker.com/get-started/get-docker/'
}

# Windows PowerShell adds its own text to error output unless each line is turned into a string.
$answer = & docker version --format '{{.Server.Os}}' 2>&1 | ForEach-Object { "$_" } | Out-String
if ($LASTEXITCODE -ne 0) {
    Write-Host "Docker says: $($answer.Trim())"
    Exit-WithError 'Docker cannot be used. Is Docker Desktop running?'
}

if ($answer.Trim() -eq 'windows') {
    Exit-WithError 'Docker Desktop is set to Windows containers. Choose "Switch to Linux containers" in its menu.'
}

& docker image inspect $image 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    Exit-WithError 'The build image is missing. Run setup-xdk.ps1 first.'
}

& docker volume inspect $volume 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    Exit-WithError "There is no XDK in the Docker volume '$volume'. Run setup-xdk.ps1 first."
}

$logs = Join-Path $PSScriptRoot 'logs'
if (-not (Test-Path -LiteralPath $logs)) {
    New-Item -ItemType Directory -Path $logs | Out-Null
}

$log = '{0}-{1:yyyyMMdd-HHmmss}.log' -f ((Split-Path -Leaf $project) -replace '[\\/:]', ''), (Get-Date)
$buildArguments = @('build', '--log', "/logs/$log")

# The container sees only the project folder, so it cannot find a git repository that starts above it.
$folder = Split-Path -Parent $project
while ($folder) {
    if (Test-Path -LiteralPath (Join-Path $folder '.git')) {
        $buildArguments += '--part-of-repo'
        break
    }
    $folder = Split-Path -Parent $folder
}

if ($Configuration) {
    $buildArguments += '--configuration', $Configuration
}

if ($Solution) {
    $buildArguments += '--solution', $Solution
}

if ($IncludeDisabled) {
    $buildArguments += '--include-disabled'
}

if ($Rebuild) {
    $buildArguments += '--rebuild'
}

if ($Options) {
    $buildArguments += $Options
}

Write-Host "Project: $project"

# The container only sees a pipe, so it is told when a terminal shows its output.
$color = @()
if (-not $env:NO_COLOR -and -not [Console]::IsOutputRedirected) {
    $color = '--env', 'XBOX360_BUILD_COLOR=1'
}

$stoppedByUser = 130
$status = $null
try {
    & docker run --rm --init @color --volume "${project}:/src" --volume "${logs}:/logs" --volume "${volume}:/xdk:ro" $image @buildArguments
    $status = $LASTEXITCODE
} finally {
    # After Ctrl-C "powershell -File" would report success. In an open PowerShell window this would close the window.
    if ($null -eq $status -and [Environment]::GetCommandLineArgs() -contains '-File') {
        $Host.SetShouldExit($stoppedByUser)
    }
}

$logPath = Join-Path $logs $log
if (Test-Path -LiteralPath $logPath) {
    Write-Host "Full log: $logPath"
}

exit $status
