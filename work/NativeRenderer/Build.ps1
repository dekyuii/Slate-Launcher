param([Parameter(Mandatory=$true)][string]$Jdk,[Parameter(Mandatory=$true)][string]$Libraries,[Parameter(Mandatory=$true)][string]$ClientJar,[Parameter(Mandatory=$true)][string]$Zig)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$jdk=(Resolve-Path $Jdk).Path
$client=(Resolve-Path $ClientJar).Path
$lib=(Resolve-Path $Libraries).Path
$zig=(Resolve-Path $Zig).Path
if((Get-FileHash $client -Algorithm SHA1).Hash -ne '740A125B83DD3447FEAA3C5E891EAD7FBB21AE28'){throw 'Expected the official 1.21.6 client'}
$b=Join-Path $root ("outputs/NativeBuild-"+[Guid]::NewGuid().ToString("N"))
New-Item -Type Directory $b | Out-Null
Copy-Item "$PSScriptRoot/*.java","$PSScriptRoot/interop.c" $b
Push-Location $b
try{
$src="$b/src";$dir="$b/app";New-Item -Type Directory -Force $src,"$dir/blocks"|Out-Null
Copy-Item "$root/work/*.cs","$root/work/Slate.g.resources","$root/work/Slate.manifest","$root/work/slate.ico","$root/work/java-icon.png","$root/work/minecraft.png","$root/work/icons.json" $src
Copy-Item "$root/outputs/Desktop/*" $dir -Recurse -Force -Exclude Slate.exe,blocks,interop.dll,Validation

@("$jdk/bin/java.exe",$lib,$client)|Set-Content "$dir/blocks/runtime.txt"
& $zig cc -shared -O2 -I"$jdk/include" -I"$jdk/include/win32" interop.c -o app/interop.dll -ld3d9 -lopengl32 -luser32
if($LASTEXITCODE){throw 'D3D build failed'}
& "$jdk/bin/javac.exe" -encoding UTF-8 -proc:none -d "$dir/blocks" -cp "$lib/*;$client" (Get-ChildItem *.java).Name
if($LASTEXITCODE){throw 'Java build failed'}
Set-Location $src
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
$option='/define:APPLICATION'
$build=(Get-Content "$root/work/design.ps1" |Where-Object {$_ -like '*target:winexe*'})
& ([scriptblock]::Create($build))
if($LASTEXITCODE){throw 'Build failed'}
Copy-Item "$PSScriptRoot/motion/*.poses" "$dir/blocks"
Write-Output "$dir/Slate.exe"
}finally{Pop-Location}


