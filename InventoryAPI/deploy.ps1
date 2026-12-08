[CmdletBinding()]
param(
    [ValidateSet('Release','Debug')]
    [string]$Configuration = 'Release',

    [string]$ProjectPath = '.\\InventoryAPI.csproj',
    [string]$PublishDir = '.\\publish',

    [ValidateSet('FileCopy','MsDeploy')]
    [string]$DeployMode = 'FileCopy',

    [string]$TargetPath,

    [string]$MsDeployComputerName,
    [string]$MsDeploySiteName,
    [string]$MsDeployUserName,
    [string]$MsDeployPassword,
    [ValidateSet('Basic','NTLM')]
    [string]$MsDeployAuthType = 'Basic',
    [switch]$AllowUntrusted,

    [switch]$RestartIIS,
    [string]$AppPoolName,
    [string]$WebsiteName,
    [string]$ServiceName,

    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

function Write-Step {
    param([string]$Message)
    Write-Host "`n=== $Message ===" -ForegroundColor Cyan
}

function Require-Value {
    param(
        [string]$Name,
        [string]$Value
    )
    if ([string]::IsNullOrWhiteSpace($Value)) {
        throw "Missing required parameter: $Name"
    }
}

function Invoke-CommandChecked {
    param(
        [string]$File,
        [string[]]$Arguments
    )

    Write-Host ("{0} {1}" -f $File, ($Arguments -join ' ')) -ForegroundColor DarkGray
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code ${LASTEXITCODE}: $File"
    }
}

Write-Step 'Publish project'
$publishArgs = @('publish', $ProjectPath, '-c', $Configuration, '-o', $PublishDir)
if ($SkipBuild) {
    $publishArgs += '--no-build'
}
Invoke-CommandChecked -File 'dotnet' -Arguments $publishArgs

$resolvedPublish = (Resolve-Path $PublishDir).Path

if ($DeployMode -eq 'FileCopy') {
    Write-Step 'Deploy with file copy'
    Require-Value -Name 'TargetPath' -Value $TargetPath

    if (-not (Test-Path $TargetPath)) {
        New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
    }

    $resolvedTarget = (Resolve-Path $TargetPath).Path
    $source = Join-Path $resolvedPublish '*'

    Write-Host "Copying from '$resolvedPublish' to '$resolvedTarget'" -ForegroundColor Yellow
    Copy-Item -Path $source -Destination $resolvedTarget -Recurse -Force
}
else {
    Write-Step 'Deploy with msdeploy'
    Require-Value -Name 'MsDeployComputerName' -Value $MsDeployComputerName
    Require-Value -Name 'MsDeploySiteName' -Value $MsDeploySiteName
    Require-Value -Name 'MsDeployUserName' -Value $MsDeployUserName
    Require-Value -Name 'MsDeployPassword' -Value $MsDeployPassword

    $msdeploy = 'msdeploy'
    $allowUntrustedArg = if ($AllowUntrusted) { @('-allowUntrusted') } else { @() }

    $dest = "contentPath='$MsDeploySiteName',computerName='$MsDeployComputerName',userName='$MsDeployUserName',password='$MsDeployPassword',authType='$MsDeployAuthType'"

    $args = @(
        '-verb:sync',
        "-source:contentPath='$resolvedPublish'",
        "-dest:$dest"
    ) + $allowUntrustedArg

    Invoke-CommandChecked -File $msdeploy -Arguments $args
}

if ($RestartIIS) {
    Write-Step 'Restart target'

    if (-not [string]::IsNullOrWhiteSpace($ServiceName)) {
        Restart-Service -Name $ServiceName -Force
        Write-Host "Service restarted: $ServiceName" -ForegroundColor Green
    }
    elseif (-not [string]::IsNullOrWhiteSpace($AppPoolName)) {
        Import-Module WebAdministration
        Restart-WebAppPool -Name $AppPoolName
        Write-Host "App Pool restarted: $AppPoolName" -ForegroundColor Green
    }
    elseif (-not [string]::IsNullOrWhiteSpace($WebsiteName)) {
        Import-Module WebAdministration
        Restart-WebItem "IIS:\\Sites\\$WebsiteName"
        Write-Host "Website restarted: $WebsiteName" -ForegroundColor Green
    }
    else {
        iisreset | Out-Null
        Write-Host 'IIS reset done.' -ForegroundColor Green
    }
}

Write-Step 'Done'
Write-Host 'Deploy completed successfully.' -ForegroundColor Green
