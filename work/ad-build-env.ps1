$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks','System.Collections') | ForEach-Object { '/r:'+(Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\$_" -Recurse -Filter "$_.dll" | Select-Object -First 1 -Expand FullName) }
$refs+=@("/r:$fx\System.Runtime.WindowsRuntime.dll") + @('Foundation','Media','Storage').ForEach({"/r:$env:windir\System32\WinMetadata\Windows.$_.winmd"})
