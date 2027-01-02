$ErrorActionPreference="Stop"
$option=""
if($perf){$dir="perf";$option="/define:PERF"}elseif($film){$dir="film";$option="/define:FILM"}else{$dir="stage";$option="/define:APPLICATION"}
New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item Slate-Guide.md,Native-preview.md $dir
Copy-Item avalonedit/lib/net462/ICSharpCode.AvalonEdit.dll $dir
@("Platform marks used for identification. Minecraft: Mojang/Microsoft (Java launcher icon https://resources.download.minecraft.net/b6/b62ca8ec10d07e6bf5ac8dae0c8c1d2e6a1e3356 and https://www.minecraft.net/etc.clientlibs/minecraftnet/clientlibs/clientlib-site/resources/favicon-96x96.png). Slate is independent and unaffiliated.","AvalonEdit - Copyright (c) 2000-2025 AlphaSierraPapa for the SharpDevelop Team",(Get-Content third-party/Lucide-LICENSE.txt -Raw),(Get-Content type/ibm-plex-sans-OFL.txt -Raw),(Get-Content type/lilex-OFL.txt -Raw),(Get-Content type/JetBrains-OFL.txt -Raw)) | Set-Content "$dir/Notices.txt"
$fx='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$writer=[System.Resources.ResourceWriter]::new((Join-Path (Get-Location) "Slate.g.resources"))
Get-ChildItem type/*.ttf -Exclude DMSans-* | ForEach-Object {$writer.AddResource("type/"+$_.Name.ToLowerInvariant(),$_.OpenRead(),$true)}
$writer.Generate();$writer.Dispose()
& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /define:BRAND /out:brand.exe /r:$fx/WPF/PresentationCore.dll /r:$fx/WPF/PresentationFramework.dll /r:$fx/WPF/WindowsBase.dll /r:System.Xaml.dll Brand.cs
if($LASTEXITCODE){throw 'Brand compile failed'}
./brand.exe

if($LASTEXITCODE){throw 'Source build failed'}
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 $option /win32manifest:Slate.manifest /win32icon:slate.ico /out:$dir/Slate.exe /r:$fx/WPF/PresentationCore.dll /r:$fx/WPF/PresentationFramework.dll /r:$fx/WPF/WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:$dir/ICSharpCode.AvalonEdit.dll /resource:Slate.g.resources,Slate.g.resources /resource:icons.json,icons /resource:java-icon.png,Platform.Java /resource:minecraft.png,Platform.Bedrock /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Version.cs Minecraft.cs DockPanels.cs Native.cs Runner.cs Design.cs Brand.cs Polish.cs Material.cs Workspace.cs Notifications.cs Curves.cs ScrollFades.cs Glyphs.cs Theme.cs Editing.cs Suggestions.cs ProjectTools.cs WorkspaceMotion.cs Actions.cs Responsive.cs FindAcross.cs ExplorerRows.cs GitRepository.cs GitPanel.cs SourceDock.cs Convenience.cs ColorCatalog.cs AppearanceWindow.cs Platforms.cs PlatformUI.cs PlatformEditor.cs Launch.cs Horizon.cs Maker.cs StudioView.cs TextureExplorer.cs Painter.cs SceneView.cs SceneCamera.cs SceneGeometry.cs SceneMaterials.cs SceneGame.cs SceneGear.cs VoxelLighting.cs FirstPerson.cs PackShelf.cs PackTools.cs LaunchTests.cs Inspector.cs
if($LASTEXITCODE){throw 'Compile failed'}
New-Item -ItemType Directory -Force "$dir/runtime"|Out-Null
Copy-Item LaunchBuild/runtime/* "$dir/runtime" -Recurse -Force -Exclude __pycache__,*.pyc
@("","Slate Launcher is independent and not affiliated with Mojang, Microsoft or Modrinth.","Release data from Mojang's version manifest and resource pack format data from https://github.com/misode/mcmeta (summary branch).","Minecraft Launcher Lib 8.0 from https://codeberg.org/JakobDev/minecraft-launcher-lib and Python 3.12.10 are included with their licenses in runtime. See runtime/*dist-info/licenses for library notices.") | Add-Content "$dir/Notices.txt"

# Reuse the locally provisioned native dependencies when rebuilding the WPF host.
if(Test-Path "$PSScriptRoot/../outputs/Desktop/blocks/runtime.txt"){
 Copy-Item "$PSScriptRoot/../outputs/Desktop/blocks" $dir -Recurse -Force
 Copy-Item "$PSScriptRoot/../outputs/Desktop/interop.dll","$PSScriptRoot/Native-preview.md" $dir -Force
}