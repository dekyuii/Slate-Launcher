param([Parameter(Mandatory=$true)][string]$Intermediary,[Parameter(Mandatory=$true)][string]$Libraries,[string]$Output="$PSScriptRoot/slate-client-1.21.6.jar")
$ErrorActionPreference="Stop"
# Use the 1.21.6 intermediary client produced by Fabric Loader and JDK 21.
$classes=Join-Path $env:TEMP ("SlateClient-"+[Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory $classes | Out-Null
$deps=(Get-ChildItem $Libraries -Recurse -Filter '*.jar' |Where-Object {$_.Name -match '^(fabric-loader-|netty-|joml|brigadier|sponge-mixin|lwjgl-glfw|authlib|datafixerupper|guava|fastutil|lwjgl-3)' -and $_.Name -notmatch 'natives'}).FullName -join ';'
javac -proc:none -encoding UTF-8 --release 21 -d $classes -cp "$Intermediary;$deps" (Get-ChildItem "$PSScriptRoot/*.java").FullName
if($LASTEXITCODE){throw 'Client compilation failed'}
& "$PSScriptRoot/ExportDesign.ps1" -Destination $classes
jar cf $Output -C $PSScriptRoot fabric.mod.json -C $PSScriptRoot slate-client.mixins.json -C $classes slate -C $classes design
if($LASTEXITCODE){throw 'Client packaging failed'}