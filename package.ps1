param(
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][string]$FFmpeg,
    [switch]$Archive
)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $root){throw "Use a new packaging directory: $root"}
$payload=Join-Path $root 'NoMercyForge'
& "$PSScriptRoot/build.ps1" -Destination $payload -FFmpeg $FFmpeg
if($LASTEXITCODE){throw 'Portable build failed'}
$children=@(Get-ChildItem -LiteralPath $root -Force)
if($children.Count -ne 1 -or $children[0].Name -cne 'NoMercyForge'){throw 'Unexpected package layout'}
if(!$Archive){return}

# Upload-artifact zips the parent itself. Release assets need an explicit ZIP.
$version=([xml](Get-Content -LiteralPath "$PSScriptRoot/Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$zip=Join-Path (Split-Path $root) "NoMercyForge-$version-win-x64.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($root,$zip)
$reader=[IO.Compression.ZipFile]::OpenRead($zip)
try{
    foreach($entry in $reader.Entries){
        if(!$entry.FullName.StartsWith('NoMercyForge/',[StringComparison]::Ordinal)){throw "Unexpected archive entry: $($entry.FullName)"}
    }
    foreach($name in 'NoMercyForge.exe','forge.exe','ffmpeg.exe','coreclr.dll','docs/How-to-use.md'){
        if(!$reader.GetEntry("NoMercyForge/$name")){throw "Missing $name in archive"}
    }
}finally{$reader.Dispose()}
"$((Get-FileHash -LiteralPath $zip).Hash)  $([IO.Path]::GetFileName($zip))" |
    Set-Content -LiteralPath (Join-Path (Split-Path $root) 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Verified $zip"
