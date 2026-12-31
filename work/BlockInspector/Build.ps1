param([Parameter(Mandatory=$true)][string]$Jdk,[Parameter(Mandatory=$true)][string]$Libraries,[Parameter(Mandatory=$true)][string]$ClientJar,[Parameter(Mandatory=$true)][string]$Zig)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$jdk=(Resolve-Path $Jdk).Path
$client=(Resolve-Path $ClientJar).Path
$lib=(Resolve-Path $Libraries).Path
$zig=(Resolve-Path $Zig).Path
if((Get-FileHash $client -Algorithm SHA1).Hash -ne '740A125B83DD3447FEAA3C5E891EAD7FBB21AE28'){throw 'Expected the official 1.21.6 client'}
$b=Join-Path $root ("outputs/BlockBuild-"+[Guid]::NewGuid().ToString("N"))
New-Item -Type Directory $b | Out-Null
Copy-Item "$PSScriptRoot/*.java","$PSScriptRoot/Inspector.cs","$PSScriptRoot/interop.c" $b
Push-Location $b
try{
$src="$b/src";$dir="$b/app";New-Item -Type Directory -Force $src,"$dir/blocks"|Out-Null
Copy-Item "$root/work/*.cs","$root/work/Slate.g.resources","$root/work/Slate.manifest","$root/work/slate.ico","$root/work/java-icon.png","$root/work/minecraft.png","$root/work/icons.json" $src
Copy-Item "$root/outputs/Desktop/*" $dir -Recurse -Force -Exclude Slate.exe,Native-preview.md

@("$jdk/bin/java.exe",$lib,$client)|Set-Content "$dir/blocks/runtime.txt"
& $zig cc -shared -O2 -I"$jdk/include" -I"$jdk/include/win32" interop.c -o app/interop.dll -ld3d9 -lopengl32 -luser32
if($LASTEXITCODE){throw 'D3D build failed'}
& "$jdk/bin/javac.exe" -encoding UTF-8 -proc:none -d "$dir/blocks" -cp "$lib/*;$client" (Get-ChildItem *.java).Name
if($LASTEXITCODE){throw 'Java build failed'}
$src="$b/src";$dir="$b/app";Set-Location $src
function Set-LabSource($file,$content){[IO.File]::WriteAllText("$src/$file.cs",$content)}
function Read-LabSource($file){[IO.File]::ReadAllText("$root/work/$file.cs")}
Set-LabSource Launch ((Read-LabSource Launch).Replace(':"Minecraft");',':BlockTest?"BlockChecks-"+Guid.NewGuid().ToString("N"):"BlockStudio");').Replace('  if(!releases.ContainsKey(opt.version))', '  opt.version="1.21.6";var lib=Path.Combine(Path.GetDirectoryName(data),"Minecraft","textures","1.21.6.zip");var dst=Path.Combine(home,"textures","1.21.6.zip");if(File.Exists(lib)&&!File.Exists(dst)){Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(lib,dst);}if(!releases.ContainsKey(opt.version))').Replace('Math.Min(1072,area.Width)','Math.Min(1340,area.Width)').Replace('Math.Min(708,area.Height)','Math.Min(800,area.Height)').Replace('LaunchView("Home");if(launcherTest)','LaunchView("Pack Studio");if(launcherTest)'))
Set-LabSource StudioView ((Read-LabSource StudioView).Replace('Put(head,Tool("box","Local 3D draft",OpenScene),Dock.Right);if(HasBridge)Put(head,Tool("play","Live Minecraft preview",NativeLaunch),Dock.Right);','Put(head,Tool("box","Block inspector",BlockOpen),Dock.Right);').Replace('   await Library();','   await Library();if(Visible&&live==null&&version=="1.21.6"&&entries.Count>0)BlockOpen();'))
Set-LabSource SceneView ((Read-LabSource SceneView).Replace('void CloseScene(){StopMonitor();','void CloseScene(){BlockStop();StopMonitor();').Replace('if(heartbeat!=null){splitScene','if(inspection!=null||heartbeat!=null){splitScene').Replace('void SceneControls(){if(heartbeat!=null)','void SceneControls(){if(inspection!=null||heartbeat!=null)'))
Set-LabSource SceneMaterials ((Read-LabSource SceneMaterials).Replace('void QueueScene(){','void QueueScene(){if(inspection!=null){inspection.Change();return;}').Replace('void RefreshSubject(){','void RefreshSubject(){if(inspection!=null)return;').Replace('void LoadScene(){','void LoadScene(){if(inspection!=null){inspection.Change();return;}'))
Set-LabSource SceneCamera ((Read-LabSource SceneCamera).Replace('if(live==null||expanded)return false;', 'if(live==null||expanded||inspection!=null)return false;'))
Set-LabSource Minecraft ((Read-LabSource Minecraft).Replace('if(live==null)OpenScene();','if(live==null)BlockOpen();'))
Copy-Item "$b/Inspector.cs" $src -Force
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
$option='/define:APPLICATION'
$build=(Get-Content "$root/work/design.ps1" |Where-Object {$_ -like '*target:winexe*'})+' Inspector.cs'
& ([scriptblock]::Create($build))
if($LASTEXITCODE){throw "Build failed"}
Write-Output "$dir/Slate.exe"
}finally{Pop-Location}
