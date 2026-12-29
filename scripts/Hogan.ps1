param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Game,
    [string]$Forge=(Join-Path $PSScriptRoot '../forge.exe'),
    [switch]$Install
)
$ErrorActionPreference='Stop'
function Invoke-ForgeCommand {
    & $Forge @args
    if($LASTEXITCODE){throw "Forge returned $LASTEXITCODE"}
}
Invoke-ForgeCommand validate --source $Source --entry 0322
Invoke-ForgeCommand moves --source $Source --entry 0322
Invoke-ForgeCommand plan --source $Source --game $Game --entry 0322
if($Install){
    $done=Invoke-ForgeCommand install --source $Source --game $Game --entry 0322 | ConvertFrom-Json
    Invoke-ForgeCommand smooth-play --source $done.FirstRoster
}
