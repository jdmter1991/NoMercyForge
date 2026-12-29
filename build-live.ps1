param([Parameter(Mandatory)][string]$Destination,[Parameter(Mandatory)][string]$FFmpeg)
$ErrorActionPreference="Stop"
$root=[IO.Path]::GetFullPath($Destination)
if(Test-Path $root){throw "Use a fresh output directory to avoid packaging user files."}
$tool=Join-Path $root Forge
& "$PSScriptRoot/build.ps1" -Destination $tool -FFmpeg $FFmpeg
if($LASTEXITCODE){throw "Portable build failed"}
dotnet publish "$PSScriptRoot/src/Forge.Gui/Forge.Gui.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $root
if($LASTEXITCODE){throw "Single-file editor failed"}
"Forge integrated HD catalog v1"|Set-Content "$root/ForgeLive.v1" -Encoding ascii
Copy-Item "$PSScriptRoot/docs/Forge-Live.md" "$root/README-LIVE.md"
if(!(Test-Path "$root/NoMercyForge.exe")){throw "Editor missing"}
