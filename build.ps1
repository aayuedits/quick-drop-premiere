# Quick Drop build: helper + extension ko ek QuickDrop_Setup.exe mein pack karta hai.
$ErrorActionPreference = "Stop"
$root  = $PSScriptRoot
$csc   = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$build = Join-Path $root "build"
$dist  = Join-Path $root "dist"
if (Test-Path $build) { Remove-Item $build -Recurse -Force }
New-Item -ItemType Directory -Force "$build\payload\extension" | Out-Null
New-Item -ItemType Directory -Force $dist | Out-Null

& $csc /nologo /target:winexe /optimize+ /out:"$build\payload\QuickDropHelper.exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll /reference:System.Web.Extensions.dll `
    "$root\helper\Program.cs" "$root\helper\Data.cs" "$root\helper\Popup.cs" "$root\helper\SettingsForm.cs"
if ($LASTEXITCODE -ne 0) { throw "Helper compile fail" }

Copy-Item "$root\extension\*" "$build\payload\extension" -Recurse

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory("$build\payload", "$build\payload.zip")

& $csc /nologo /target:winexe /optimize+ /out:"$dist\QuickDrop_Setup.exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll `
    "/resource:$build\payload.zip,payload.zip" "$root\setup\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw "Setup compile fail" }

Get-Item "$dist\QuickDrop_Setup.exe" | Select-Object Name, Length
