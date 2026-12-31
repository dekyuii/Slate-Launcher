# Run after Build.ps1. Metadata is the folder with the official client JARs and client_mappings <version>.txt.
param([Parameter(Mandatory=$true)][string]$App,[Parameter(Mandatory=$true)][string]$Metadata)
$ErrorActionPreference='Stop'
$App=(Resolve-Path $App).Path
$Metadata=(Resolve-Path $Metadata).Path
$base=Get-Content "$App/blocks/runtime.txt"
$javac=Join-Path (Split-Path $base[0]) 'javac.exe'
$hashes=@{'1.21.7'='A2DB1EA98C37B2D00C83F6867FB8BB581A593E07';'1.21.8'='A19D9BADBEA944A4369FD0059E53BF7286597576'}
foreach($v in $hashes.Keys){
 $jar="$Metadata/$v.jar"
 if((Get-FileHash $jar -Algorithm SHA1).Hash -ne $hashes[$v]){throw "Wrong Minecraft $v client"}
 $target="$App/blocks/$v"
 $generated=Join-Path $env:TEMP ("SlateBackend-"+[guid]::NewGuid().ToString("N"))
 & "$App/runtime/python.exe" -B -I "$PSScriptRoot/backend.py" $PSScriptRoot $generated $Metadata $v
 if($LASTEXITCODE){throw "Mapping failed for $v"}
 New-Item -ItemType Directory -Force $target|Out-Null
 & $javac -encoding UTF-8 -proc:none -d $target -cp "$($base[1])/*;$jar" (Get-ChildItem "$generated/*.java").FullName
 if($LASTEXITCODE){throw "Compilation failed for $v"}
 @($base[0],$base[1],$jar)|Set-Content "$target/runtime.txt" -Encoding UTF8
}