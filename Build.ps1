# Run from a Windows x64 PowerShell session. The build never launches the game.
param([string]$Runtime,[string]$AvalonEdit,[switch]$Offline)
$ErrorActionPreference='Stop'
$w=Join-Path $PSScriptRoot work
$rt=Join-Path $w 'LaunchBuild/runtime'
$cache=Join-Path $PSScriptRoot '.local'
$lib=Join-Path $w 'avalonedit/lib/net462'
New-Item -Type Directory -Force $cache,$lib | Out-Null
$pins=Get-Content "$PSScriptRoot/dependencies.json" -Raw | ConvertFrom-Json
function Get-SlateDependency([string]$url,[string]$name,[string]$sha=''){
    if(!$pins.$name -or ($sha -and $pins.$name -ne $sha)){throw "Dependency lock mismatch for $name"}
    $sha=$pins.$name
    $file=Join-Path $cache $name
    if(!(Test-Path $file)){
        if($Offline){throw "Missing offline file $name"}
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$file.part"
        Move-Item -LiteralPath "$file.part" -Destination $file
    }
    if($sha -and (Get-FileHash $file -Algorithm SHA256).Hash -ne $sha){throw "Unexpected hash for $name"}
    return $file
}
if($AvalonEdit){Copy-Item $AvalonEdit $lib -Force}
if(!(Test-Path "$lib/ICSharpCode.AvalonEdit.dll")){
    $pkg=Get-SlateDependency 'https://api.nuget.org/v3-flatcontainer/avalonedit/6.3.1.120/avalonedit.6.3.1.120.nupkg' 'avalonedit.zip'
    Expand-Archive $pkg "$w/avalonedit" -Force
}
if($Runtime){
    Copy-Item "$Runtime/*" $rt -Recurse -Force -Exclude slate.py,releases.json,python312._pth,__pycache__,*.pyc
}
if(!(Test-Path "$rt/python.exe")){
    $python=Get-SlateDependency 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' 'python312.zip'
    Expand-Archive $python $rt -Force
}
if(!$Runtime -and !$Offline){
    foreach($spec in 'minecraft-launcher-lib/8.0','requests/2.34.2','urllib3/2.8.1','idna/3.22','certifi/2026.11.20','charset-normalizer/3.5.3'){
        $meta=Invoke-RestMethod "https://pypi.org/pypi/$spec/json"
        $wheel=$meta.urls | Where-Object {$_.filename -match '(py3-none-any|cp312-cp312-win_amd64)\.whl$'} | Select-Object -First 1
        if(!$wheel){throw "No compatible wheel for $spec"}
        $zip=Get-SlateDependency $wheel.url ($wheel.filename+'.zip') $wheel.digests.sha256
        Expand-Archive $zip $rt -Force
    }
}
& "$rt/python.exe" -B -I -c 'import requests, minecraft_launcher_lib, slate'
if($LASTEXITCODE){throw 'Incomplete Python runtime'}
# Identification icons are retrieved separately from the publisher.
if(!(Test-Path "$w/java-icon.png")){
    Copy-Item (Get-SlateDependency 'https://resources.download.minecraft.net/b6/b62ca8ec10d07e6bf5ac8dae0c8c1d2e6a1e3356' 'java.png') "$w/java-icon.png"
}
if(!(Test-Path "$w/minecraft.png")){
    Copy-Item (Get-SlateDependency 'https://www.minecraft.net/etc.clientlibs/minecraftnet/clientlibs/clientlib-site/resources/favicon-96x96.png' 'bedrock.png') "$w/minecraft.png"
}
Push-Location $w
try {
    & "$w/design.ps1"
    if($LASTEXITCODE){throw 'Slate compilation failed'}
    $dest=Join-Path $PSScriptRoot 'outputs/Desktop'
    New-Item -ItemType Directory -Force $dest|Out-Null
    Copy-Item "$w/stage/*" $dest -Recurse -Force
    Write-Output "$dest/Slate.exe"
} finally {Pop-Location}
