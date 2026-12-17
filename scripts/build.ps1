param([switch]$Staging)
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
$output = if ($Staging) { ".cache/staging" } else { "release" }
$version = "1.0.3537.50"
$expected = "5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA"
New-Item -ItemType Directory -Force .cache,$output,"$output/ui" | Out-Null
if (!(Test-Path .cache/webview.zip)) {
  Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile .cache/webview.zip
}
if ((Get-FileHash .cache/webview.zip).Hash -ne $expected) { throw "Unexpected WebView2 SDK checksum" }
if (!(Test-Path .cache/webview/lib/net462/Microsoft.Web.WebView2.Core.dll)) {
  Expand-Archive -LiteralPath .cache/webview.zip -DestinationPath .cache/webview -Force
}
Copy-Item .cache/webview/lib/net462/Microsoft.Web.WebView2.Core.dll,.cache/webview/lib/net462/Microsoft.Web.WebView2.WinForms.dll,.cache/webview/runtimes/win-x64/native/WebView2Loader.dll,.cache/webview/LICENSE.txt,.cache/webview/NOTICE.txt "$output/" -Force
Copy-Item -Path dist/index.html,dist/assets -Destination "$output/ui/" -Recurse -Force
foreach ($package in 'react','react-dom','scheduler','lucide-react','tailwindcss') {
  Copy-Item "node_modules/$package/LICENSE" "$output/LICENSE-$package.txt" -Force
}
Add-Type -AssemblyName System.Drawing
$bitmap = New-Object System.Drawing.Bitmap 64,64
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = 'AntiAlias'
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.Point]::new(32,0)),([System.Drawing.Point]::new(32,64)),([System.Drawing.Color]::FromArgb(80,182,255)),([System.Drawing.Color]::FromArgb(42,65,209))
$graphics.FillEllipse($brush,1,1,62,62)
$graphics.FillPolygon([System.Drawing.Brushes]::White,[System.Drawing.Point[]]@(
  [System.Drawing.Point]::new(9,44),[System.Drawing.Point]::new(28,15),[System.Drawing.Point]::new(38,31),
  [System.Drawing.Point]::new(43,24),[System.Drawing.Point]::new(56,44)
))
$icon = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
$stream = [System.IO.File]::Create((Join-Path $PWD '.cache/alpine.ico'))
$icon.Save($stream)
$stream.Dispose()
$graphics.Dispose()
$bitmap.Dispose()
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('Foundation','Devices','Media','Networking','Storage','System','ApplicationModel') | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
& "$fx\csc.exe" /nologo /target:winexe /win32icon:.cache\alpine.ico /platform:x64 /optimize+ /r:System.Management.dll /r:System.Web.Extensions.dll /r:$fx\System.Runtime.dll /r:$fx\System.Runtime.WindowsRuntime.dll /r:$fx\System.Runtime.InteropServices.WindowsRuntime.dll /r:$output\Microsoft.Web.WebView2.Core.dll /r:$output\Microsoft.Web.WebView2.WinForms.dll @refs /out:$output\Alpine.exe native\*.cs
if ($LASTEXITCODE) { throw "Desktop compilation failed" }
Write-Output "Built $output\Alpine.exe"
