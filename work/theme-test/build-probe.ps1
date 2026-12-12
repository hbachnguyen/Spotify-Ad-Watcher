. .\ad-build-env.ps1
$src=@('Watcher.cs','WatcherWindow.cs','Appearance.cs','Playback.cs','Statistics.cs','AlbumCover.cs','RangeSelector.cs','History.cs','HistoryRows.cs','FixedViewport.cs','SpotifyMeter.cs','BeatEnvelope.cs','NativeGlass.cs','Wallpaper.cs','DesktopWallpaper.cs')
$refs+=@("/r:$env:windir\System32\WinMetadata\Windows.UI.winmd","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll")
if($args[0] -eq "test"){
& "$fx\csc.exe" /nologo /codepage:65001 /main:ActualGlass /win32manifest:watcher.manifest /resource:Watcher.ico,Watcher.ico /out:theme-test\ActualGlass.exe $refs $src theme-test\ActualGlass.cs
if($LASTEXITCODE -eq 0){& .\theme-test\ActualGlass.exe}
}else{
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:watcher.manifest /win32icon:Watcher.ico /resource:Watcher.ico,Watcher.ico /out:SpotifyAdWatcher.exe $refs $src
}


