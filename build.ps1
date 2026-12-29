param([string]$Destination=(Join-Path $PSScriptRoot 'publish'),[string]$FFmpeg="")
$ErrorActionPreference="Stop"
$destinationPath=[IO.Path]::GetFullPath($Destination)
foreach($project in @('Forge.Cli','Forge.Gui')){
    dotnet publish "$PSScriptRoot/src/$project/$project.csproj" -c Release -r win-x64 --self-contained true -o $destinationPath
    if($LASTEXITCODE){throw "Publish failed for $project"}
}
foreach($guide in 'README.md','docs','scripts'){
    if(Test-Path -LiteralPath "$PSScriptRoot/$guide"){
        Copy-Item -LiteralPath "$PSScriptRoot/$guide" -Destination $destinationPath -Recurse -Force
    }
}
$packages=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget/packages'}
foreach($runtime in 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64'){
    $version=(Get-ChildItem -LiteralPath "$packages/$runtime" -Directory | Where-Object {$_.Name -like '10.0.*'} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1).Name
    if($runtime -like 'microsoft.netcore.*'){
        foreach($file in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT'){Copy-Item -LiteralPath "$packages/$runtime/$version/$file" -Destination $destinationPath -Force}
    }else{Copy-Item -LiteralPath "$packages/$runtime/$version/LICENSE" -Destination "$destinationPath/WINDOWS-DESKTOP-LICENSE.txt" -Force}
}
if(!$FFmpeg){
    $detected=Get-Command -Name ffmpeg.exe -CommandType Application -ErrorAction SilentlyContinue|Select-Object -First 1
    if($detected){$FFmpeg=$detected.Source}
}
if($FFmpeg){
    $binary=(Get-Item -LiteralPath $FFmpeg).FullName
    $decoder=Join-Path $destinationPath 'ffmpeg.exe'
    if($binary -ne $decoder){Copy-Item -LiteralPath $binary -Destination $decoder -Force}
    & $decoder -version|Select-Object -First 1
    if($LASTEXITCODE){throw 'FFmpeg smoke test failed'}
}elseif(!(Test-Path -LiteralPath (Join-Path $destinationPath 'ffmpeg.exe'))){
    Write-Warning 'Video support needs ffmpeg.exe. Pass -FFmpeg PATH for a complete portable build.'
}
foreach($name in 'forge.exe','NoMercyForge.exe','coreclr.dll','PresentationCore.dll','LICENSE.txt','THIRD-PARTY-NOTICES.txt'){
    if(!(Test-Path -LiteralPath "$destinationPath/$name")){throw "Portable build is missing $name"}
}
& "$destinationPath/forge.exe" help
if($LASTEXITCODE){throw "CLI smoke test failed"}
