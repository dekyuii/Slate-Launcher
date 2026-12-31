param([Parameter(Mandatory=$true)][string]$MixinJar)
$ErrorActionPreference="Stop"
$classes=Join-Path $env:TEMP ("SlateBridge-"+[Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory $classes | Out-Null
# Compile with JDK 21 and Fabric sponge-mixin 0.15.5+mixin.0.8.7
javac --release 21 -proc:none -encoding UTF-8 -cp $MixinJar -d $classes "$PSScriptRoot/FrameHook.java" "$PSScriptRoot/Bridge.java"
if($LASTEXITCODE){throw "Bridge compilation failed"}
jar cf "$PSScriptRoot/../LaunchBuild/runtime/slate-preview.jar" -C $classes . -C $PSScriptRoot fabric.mod.json -C $PSScriptRoot slate.mixins.json
if($LASTEXITCODE){throw "Bridge packaging failed"}
