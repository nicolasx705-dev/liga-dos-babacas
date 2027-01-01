$ErrorActionPreference = 'Stop'
$root = "D:\Trabalho\jogos\mono3d_launcher"
$dist = "$root\dist"
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe (.NET 4.8) nao encontrado!" }

$outExe = "$dist\LigaDosBabacas_Launcher.exe"
& $csc `
    /nologo `
    "/resource:$root\roster.jpg,roster.jpg" `
    "/resource:$root\brand.png,brand.png" `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /out:$outExe `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Net.Http.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Web.Extensions.dll `
    /r:System.IO.Compression.dll `
    /r:System.IO.Compression.FileSystem.dll `
    "$root\Launcher.cs" "$root\Delta.cs"

if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao do launcher (exit $LASTEXITCODE)" }
Copy-Item "$root\launcher_config.json" "$dist\launcher_config.json" -Force
Get-Item $outExe | Select-Object FullName, @{N='SizeKB';E={[math]::Round($_.Length/1KB,1)}}, LastWriteTime | Format-Table -AutoSize
