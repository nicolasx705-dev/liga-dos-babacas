param(
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$Notes = "Atualizacao do Liga dos Babacas (Mono3D Online).",
    [string]$Repo = "",
    [string]$RuntimeVersion = "1",
    [switch]$SkipExport
)

$ErrorActionPreference = 'Stop'
$gameRoot = "D:\Trabalho\jogos\mono3d_online"
$launcherRoot = "D:\Trabalho\jogos\mono3d_launcher"
$stage = "$launcherRoot\release_stage\$Version"
$cfgPath = "$launcherRoot\launcher_config.json"

if ($Repo -eq "" -and (Test-Path $cfgPath)) {
    $cfg = Get-Content $cfgPath -Raw | ConvertFrom-Json
    $Repo = $cfg.repo
}
if ($Repo -eq "" -or $Repo.StartsWith("SEU_USUARIO/")) {
    throw "Informe -Repo 'SEU_USER/liga-dos-babacas' ou configure launcher_config.json primeiro."
}

# Verifica autenticacao GitHub CLI
& gh auth status 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "GitHub CLI (gh) nao esta autenticado. Rode 'gh auth login --web' primeiro."
}

if (-not $SkipExport) {
    $godot = (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine*" -Recurse -Filter "*console.exe" | Select-Object -First 1).FullName
    $fresh = "$gameRoot\export\build_fresh"
    if (Test-Path $fresh) { Remove-Item $fresh -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $fresh | Out-Null
    Write-Host "=== 1. Exportando build limpa na Godot ==="
    & $godot --headless --path $gameRoot --export-release "Windows Desktop" "$fresh\Mono3D_Online.exe" 2>&1 | Select-String "DONE|ERROR"
    if ($LASTEXITCODE -ne 0) { throw "Erro no export da Godot!" }
    Copy-Item "$fresh\Mono3D_Online.exe" "$gameRoot\export\win\Mono3D_Online.exe" -Force
    Copy-Item "$fresh\Mono3D_Online.pck" "$gameRoot\export\win\Mono3D_Online.pck" -Force
    Remove-Item $fresh -Recurse -Force
}

Write-Host "=== 2. Compilando Launcher atualizado ==="
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$cfgObj = @{ repo = $Repo; api_base = "https://api.github.com"; auto_update = $true }
[System.IO.File]::WriteAllText($cfgPath, ($cfgObj | ConvertTo-Json), $utf8NoBom)
& "$launcherRoot\build_launcher.ps1"

Write-Host "=== 3. Empacotando Runtime + GameData separados ==="
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$rtDir = "$stage\rt"
$dataDir = "$stage\data"
New-Item -ItemType Directory -Force -Path "$rtDir\bin_tools", $dataDir | Out-Null

Copy-Item "$gameRoot\export\win\Mono3D_Online.exe" "$rtDir\Mono3D_Online.exe" -Force
Copy-Item "$gameRoot\export\win\bin_tools\cloudflared.exe" "$rtDir\bin_tools\cloudflared.exe" -Force
Copy-Item "$gameRoot\export\win\Mono3D_Online.pck" "$dataDir\Mono3D_Online.pck" -Force
Copy-Item "$gameRoot\export\win\LEIA-ME_COMO_JOGAR_ONLINE.txt" "$dataDir\LEIA-ME_COMO_JOGAR_ONLINE.txt" -Force

Add-Type -AssemblyName System.IO.Compression.FileSystem
$rtZip = "$stage\Mono3D_Runtime.zip"
$dataZip = "$stage\Mono3D_GameData.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($rtDir, $rtZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
[System.IO.Compression.ZipFile]::CreateFromDirectory($dataDir, $dataZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$rtSha = (Get-FileHash $rtZip -Algorithm SHA256).Hash.ToLower()
$dataSha = (Get-FileHash $dataZip -Algorithm SHA256).Hash.ToLower()

$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$manifest = @{
    version = $tag
    runtime_version = $RuntimeVersion
    changelog = $Notes
    runtime_asset = "Mono3D_Runtime.zip"
    data_asset = "Mono3D_GameData.zip"
    runtime_sha256 = $rtSha
    data_sha256 = $dataSha
    launcher_version = "1.0.0"
    launcher_asset = "LigaDosBabacas_Launcher.exe"
}
$manifestPath = "$stage\release_manifest.json"
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json), $utf8NoBom)

Write-Host "=== 4. Publicando Release $tag no GitHub ($Repo) ==="
& gh release create $tag `
    $manifestPath `
    $rtZip `
    $dataZip `
    "$launcherRoot\dist\LigaDosBabacas_Launcher.exe" `
    "$launcherRoot\dist\launcher_config.json" `
    --repo $Repo `
    --title "Liga dos Babacas $tag" `
    --notes $Notes

if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar release no GitHub!" }
Write-Host "SUCESSO! Release $tag publicada em https://github.com/$Repo/releases/tag/$tag"
