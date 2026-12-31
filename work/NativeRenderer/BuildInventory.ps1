param([Parameter(Mandatory=$true)][string]$App,[Parameter(Mandatory=$true)][string]$Libraries,[Parameter(Mandatory=$true)][string]$ClientJar)
$ErrorActionPreference='Stop'
$App=(Resolve-Path $App).Path
$Libraries=(Resolve-Path $Libraries).Path
$ClientJar=(Resolve-Path $ClientJar).Path
if((Get-FileHash $ClientJar -Algorithm SHA1).Hash -ne '30C73B1C5DA787909B2F73340419FDF13B9DEF88'){throw 'Expected Minecraft 1.21.1'}
$java=(Get-Content "$App/blocks/runtime.txt")[0]
$target="$App/blocks/1.21.1"
New-Item -ItemType Directory -Force $target|Out-Null
$generated=New-Item -ItemType Directory (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
& "$App/runtime/python.exe" -B -I "$PSScriptRoot/legacy/prepare.py" $PSScriptRoot $generated.FullName
if($LASTEXITCODE){throw 'Model preparation failed'}
& (Join-Path (Split-Path $java) 'javac.exe') -encoding UTF-8 -proc:none -d $target -cp "$Libraries/*;$ClientJar" "$PSScriptRoot/legacy/Draw.java" "$generated/Models.java" "$PSScriptRoot/Probe.java" "$PSScriptRoot/Catalog.java"
if($LASTEXITCODE){throw 'Inventory build failed'}
@($java,$Libraries,$ClientJar)|Set-Content "$target/runtime.txt" -Encoding UTF8