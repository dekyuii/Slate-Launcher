param(
 [Parameter(Mandatory=$true)][string]$ClientJar,
 [Parameter(Mandatory=$true)][string]$Jdk,
 [Parameter(Mandatory=$true)][string]$Zig,
 [string]$Python="python",
 [switch]$Editor
)
$ErrorActionPreference='Stop'
$jdk=(Resolve-Path $Jdk).Path
$zig=(Resolve-Path $Zig).Path
$env:SLATE_CLIENT=(Resolve-Path $ClientJar).Path
if((Get-FileHash $env:SLATE_CLIENT -Algorithm SHA1).Hash -ne "740A125B83DD3447FEAA3C5E891EAD7FBB21AE28"){throw "Expected official 1.21.6 client"}
$src=(Resolve-Path "$PSScriptRoot/..").Path
$d=Join-Path $env:TEMP ("SlateGpu-"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $d |Out-Null
"Working folder $d"
Copy-Item "$PSScriptRoot/*.java","$PSScriptRoot/*.cs","$PSScriptRoot/*.c","$PSScriptRoot/deps.py" $d
Push-Location $d
try{
 & $Python -B deps.py
 if($LASTEXITCODE){throw "Dependency verification failed"}
 & $zig cc -shared -O2 -I"$jdk/include" -I"$jdk/include/win32" interop.c -o interop.dll -ld3d9 -lopengl32 -luser32
 if($LASTEXITCODE){throw "Interop build failed"}
 & "$jdk/bin/javac.exe" -proc:none -d . -cp "lib/*;$env:SLATE_CLIENT" Probe.java NativeTarget.java
 if($LASTEXITCODE){throw "Java build failed"}
 foreach($stage in "mip","sprite"){
  & "$jdk/bin/java.exe" -cp ".;lib/*;$env:SLATE_CLIENT" lab.Probe $stage
  if($LASTEXITCODE){throw "Failed $stage"}
 }
 Set-Location $d;$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'; & "$fx/csc.exe" /nologo /platform:x64 /optimize+ /r:$fx/WPF/PresentationCore.dll /r:$fx/WPF/PresentationFramework.dll /r:$fx/WPF/WindowsBase.dll /r:System.Xaml.dll Receiver.cs; if($LASTEXITCODE){throw 'compile failed'}; & ./Receiver.exe "$jdk/bin/java.exe"
 if($LASTEXITCODE){throw "Interop probe failed"}
 if($Editor){
 $env:SLATE_JAVA="$jdk/bin/java.exe"
$env:SLATE_PROBE=$d
$run="$d/trial-$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())"
New-Item -Type Directory "$run/src" -Force|Out-Null
Copy-Item "$src/*.cs","$src/Slate.g.resources","$src/Slate.manifest","$src/slate.ico","$src/*.png","$src/icons.json" "$run/src"
Copy-Item "$src/../outputs/Desktop" "$run/Desktop" -Recurse
Copy-Item interop.dll "$run/Desktop"
$test=@'
   var gpu=new System.Windows.Interop.D3DImage();
   var canvas=new System.Windows.Controls.Image{Source=gpu};
   sceneCard.Child=canvas;live=new SceneData();splitScene=true;SizeStudio();
   await Task.Delay(450);
   Must(sceneCard.IsVisible&&paintArea.IsVisible&&canvas.IsLoaded,"Accelerated panel mounted alongside editor");
   await Receiver.Run(Environment.GetEnvironmentVariable("SLATE_JAVA"),gpu);
   CloseScene();
'@

$receiver=(Get-Content Receiver.cs -Raw) -replace '(?s)\[STAThread\].*','}'
$receiver=$receiver.Replace("static async Task Run","public static async Task Run").Replace('RedirectStandardInput=true','WorkingDirectory=Environment.GetEnvironmentVariable("SLATE_PROBE"),RedirectStandardInput=true').Replace("Console.WriteLine(","System.IO.File.WriteAllText(""gpu.txt"",string.Format(").Replace('t[395]);','t[395]));')
[IO.File]::WriteAllText("$run/src/Receiver.cs",$receiver)
$old=[IO.File]::ReadAllText("$run/src/LaunchTests.cs")
[IO.File]::WriteAllText("$run/src/LaunchTests.cs",$old.Replace('async Task VerifyScene(){','async Task VerifyScene(){'+[Environment]::NewLine+$test+[Environment]::NewLine))
$dir="$run/Desktop"
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
$option='/define:APPLICATION'
Set-Location "$run/src"
$build=(Get-Content "$src/design.ps1" |Where-Object {$_ -like '*target:winexe*'})+' Receiver.cs'
& ([scriptblock]::Create($build))
if($LASTEXITCODE){throw "Build failed"}
$run
$p=Start-Process -FilePath "$dir/Slate.exe" -WorkingDirectory $run -ArgumentList '--launchertest' -WindowStyle Hidden -PassThru
if($p.WaitForExit(200000)){"Exit $($p.ExitCode)"}
Get-Content "$run/checks.txt" -Tail 3
if(Test-Path "$run/failed.txt"){Get-Content "$run/failed.txt" -First 6}
if(Test-Path "$run/gpu.txt"){Get-Content "$run/gpu.txt"}
 if($p.ExitCode -ne 0 -or !(Test-Path "$run/gpu.txt")){throw "Slate test failed"}
 }
}finally{Pop-Location}
