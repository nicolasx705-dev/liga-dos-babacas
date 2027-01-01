param(
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$Notes = "Atualizacao do Liga dos Babacas (Mono3D Online).",
    [string]$Repo = "",
    [string]$RuntimeVersion = "1",
    [switch]$Base,
    [switch]$SkipExport
)

$ErrorActionPreference = 'Stop'
$gameRoot = "D:\Trabalho\jogos\mono3d_online"
$launcherRoot = "D:\Trabalho\jogos\mono3d_launcher"
$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$stage = "$launcherRoot\release_stage\$tag"
$cfgPath = "$launcherRoot\launcher_config.json"
$baseStateDir = "$launcherRoot\patch_base"
$baseHashesPath = "$baseStateDir\base_hashes.json"
$baseMetaPath = "$baseStateDir\base_meta.json"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$launcherVersion = "1.2.1"

if ($Repo -eq "" -and (Test-Path $cfgPath)) {
    $cfg = (Get-Content $cfgPath -Raw).TrimStart([char]0xFEFF) | ConvertFrom-Json
    $Repo = $cfg.repo
}
if ($Repo -eq "" -or $Repo.StartsWith("SEU_USUARIO/")) {
    throw "Informe -Repo 'SEU_USER/liga-dos-babacas' ou configure launcher_config.json primeiro."
}

& gh auth status 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "GitHub CLI (gh) nao esta autenticado. Rode 'gh auth login --web' primeiro."
}

function Get-ProjectFileHashes {
    param([string]$Root)
    $map = [ordered]@{}
    $dirs = @("scripts", "scenes", "assets")
    foreach ($d in $dirs) {
        $fullDir = Join-Path $Root $d
        if (-not (Test-Path $fullDir)) { continue }
        Get-ChildItem $fullDir -Recurse -File | ForEach-Object {
            $rel = $_.FullName.Substring($Root.Length + 1).Replace('\', '/')
            # Ignora arquivos excluidos no export_presets.cfg e temporarios
            if ($rel -match '^assets/sp/' -or $rel -match '^assets/models/heroes/.*\.obj$' -or $rel.EndsWith('.import') -or $rel.EndsWith('.uid')) {
                return
            }
            $h = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()
            $map[$rel] = $h
        }
    }
    return $map
}

$godot = (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine*" -Recurse -Filter "*console.exe" | Select-Object -First 1).FullName
if (-not $godot) { throw "Godot console.exe nao encontrado!" }

Write-Host "=== 1. Compilando Launcher v$launcherVersion ==="
$cfgObj = @{ repo = $Repo; api_base = "https://api.github.com"; auto_update = $true }
[System.IO.File]::WriteAllText($cfgPath, ($cfgObj | ConvertTo-Json), $utf8NoBom)
& "$launcherRoot\build_launcher.ps1"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage, $baseStateDir | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

if ($Base) {
    # ===================== MODO BASE COMPLETA =====================
    if (-not $SkipExport) {
        $fresh = "$gameRoot\export\build_fresh"
        if (Test-Path $fresh) { Remove-Item $fresh -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $fresh | Out-Null
        Write-Host "=== 2. Exportando build BASE limpa na Godot ==="
        & $godot --headless --path $gameRoot --export-release "Windows Desktop" "$fresh\Mono3D_Online.exe" 2>&1 | Select-String "DONE|ERROR"
        if ($LASTEXITCODE -ne 0) { throw "Erro no export da Godot!" }
        Copy-Item "$fresh\Mono3D_Online.exe" "$gameRoot\export\win\Mono3D_Online.exe" -Force
        Copy-Item "$fresh\Mono3D_Online.pck" "$gameRoot\export\win\Mono3D_Online.pck" -Force
        Remove-Item $fresh -Recurse -Force
    }

    Write-Host "=== 3. Empacotando Runtime + GameData Base ==="
    $rtDir = "$stage\rt"
    $dataDir = "$stage\data"
    New-Item -ItemType Directory -Force -Path "$rtDir\bin_tools", $dataDir | Out-Null

    Copy-Item "$gameRoot\export\win\Mono3D_Online.exe" "$rtDir\Mono3D_Online.exe" -Force
    if (Test-Path "$gameRoot\export\win\bin_tools\cloudflared.exe") {
        Copy-Item "$gameRoot\export\win\bin_tools\cloudflared.exe" "$rtDir\bin_tools\cloudflared.exe" -Force
    }
    Copy-Item "$gameRoot\export\win\Mono3D_Online.pck" "$dataDir\Mono3D_Online.pck" -Force
    Copy-Item "$gameRoot\export\win\LEIA-ME_COMO_JOGAR_ONLINE.txt" "$dataDir\LEIA-ME_COMO_JOGAR_ONLINE.txt" -Force

    $rtZip = "$stage\Mono3D_Runtime.zip"
    $dataZip = "$stage\Mono3D_GameData.zip"
    [System.IO.Compression.ZipFile]::CreateFromDirectory($rtDir, $rtZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    [System.IO.Compression.ZipFile]::CreateFromDirectory($dataDir, $dataZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $rtSha = (Get-FileHash $rtZip -Algorithm SHA256).Hash.ToLower()
    $dataSha = (Get-FileHash $dataZip -Algorithm SHA256).Hash.ToLower()
    $rtUrl = "https://github.com/$Repo/releases/download/$tag/Mono3D_Runtime.zip"
    $baseDataUrl = "https://github.com/$Repo/releases/download/$tag/Mono3D_GameData.zip"

    $manifest = [ordered]@{
        version = $tag
        runtime_version = $RuntimeVersion
        base_version = $tag
        changelog = $Notes
        runtime_asset = "Mono3D_Runtime.zip"
        data_asset = "Mono3D_GameData.zip"
        patch_asset = ""
        runtime_url = $rtUrl
        base_data_url = $baseDataUrl
        runtime_sha256 = $rtSha
        data_sha256 = $dataSha
        base_data_sha256 = $dataSha
        patch_sha256 = ""
        launcher_version = $launcherVersion
        launcher_asset = "LigaDosBabacas_Launcher.exe"
    }
    $manifestPath = "$stage\release_manifest.json"
    [System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json), $utf8NoBom)

    Write-Host "=== 4. Gravando baseline (base_hashes.json + base_meta.json) para futuros patches delta ==="
    $hashes = Get-ProjectFileHashes -Root $gameRoot
    [System.IO.File]::WriteAllText($baseHashesPath, ($hashes | ConvertTo-Json), $utf8NoBom)
    $meta = [ordered]@{
        base_version = $tag
        runtime_version = $RuntimeVersion
        runtime_url = $rtUrl
        base_data_url = $baseDataUrl
        runtime_sha256 = $rtSha
        base_data_sha256 = $dataSha
        file_count = $hashes.Count
    }
    [System.IO.File]::WriteAllText($baseMetaPath, ($meta | ConvertTo-Json), $utf8NoBom)

    Write-Host "=== 5. Publicando Release BASE $tag no GitHub ($Repo) ==="
    & gh release create $tag `
        $manifestPath `
        $rtZip `
        $dataZip `
        "$launcherRoot\dist\LigaDosBabacas_Launcher.exe" `
        "$launcherRoot\dist\launcher_config.json" `
        --repo $Repo `
        --title "Liga dos Babacas $tag (Base + Patch Delta)" `
        --notes $Notes

    if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar release base no GitHub!" }
    Write-Host "SUCESSO! Release BASE $tag publicada em https://github.com/$Repo/releases/tag/$tag"
}
else {
    # ===================== MODO PATCH DELTA (KB/MB RAPIDO!) =====================
    if (-not (Test-Path $baseHashesPath) -or -not (Test-Path $baseMetaPath)) {
        throw "Baseline nao encontrada ($baseMetaPath). Publique primeiro uma release com -Base!"
    }
    $baseMeta = (Get-Content $baseMetaPath -Raw).TrimStart([char]0xFEFF) | ConvertFrom-Json
    $baseHashesObj = (Get-Content $baseHashesPath -Raw).TrimStart([char]0xFEFF) | ConvertFrom-Json
    $baseMap = @{}
    foreach ($p in $baseHashesObj.PSObject.Properties) { $baseMap[$p.Name] = $p.Value }

    Write-Host "=== 2. Calculando diff desde base $($baseMeta.base_version) ==="
    $curMap = Get-ProjectFileHashes -Root $gameRoot
    $changed = New-Object System.Collections.Generic.List[string]
    foreach ($k in $curMap.Keys) {
        if (-not $baseMap.ContainsKey($k) -or $baseMap[$k] -ne $curMap[$k]) {
            $changed.Add($k)
        }
    }
    Write-Host ("Arquivos alterados/novos desde $($baseMeta.base_version): $($changed.Count)")
    foreach ($c in $changed) { Write-Host "  + $c" }

    $listJson = "$stage\changed_files.json"
    # Garante sempre array JSON mesmo com 0 ou 1 item
    $jsonArr = if ($changed.Count -eq 0) { "[]" } elseif ($changed.Count -eq 1) { "[$($changed[0] | ConvertTo-Json)]" } else { ($changed | ConvertTo-Json) }
    [System.IO.File]::WriteAllText($listJson, $jsonArr, $utf8NoBom)

    $patchDir = "$stage\patch_root"
    New-Item -ItemType Directory -Force -Path "$patchDir\patches" | Out-Null
    $outPck = "$patchDir\patches\patch.pck"

    Write-Host "=== 3. Gerando patches/patch.pck via Godot PCKPacker ==="
    $env:PATCH_LIST_JSON = $listJson
    $env:PATCH_OUT_PCK = $outPck
    $env:PATCH_VERSION = $tag
    try {
        & $godot --headless --path $gameRoot -s "$launcherRoot\pack_patch.gd"
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $outPck)) { throw "pack_patch.gd falhou!" }
    }
    finally {
        Remove-Item Env:PATCH_LIST_JSON, Env:PATCH_OUT_PCK, Env:PATCH_VERSION -ErrorAction SilentlyContinue
    }
    # Limpa temporario criado pelo pack_patch.gd
    $pckTmp = "$patchDir\patches\_pck_tmp"
    if (Test-Path $pckTmp) { Remove-Item $pckTmp -Recurse -Force }

    if (Test-Path "$gameRoot\export\win\LEIA-ME_COMO_JOGAR_ONLINE.txt") {
        Copy-Item "$gameRoot\export\win\LEIA-ME_COMO_JOGAR_ONLINE.txt" "$patchDir\LEIA-ME_COMO_JOGAR_ONLINE.txt" -Force
    }

    $patchZip = "$stage\Mono3D_Patch.zip"
    [System.IO.Compression.ZipFile]::CreateFromDirectory($patchDir, $patchZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $patchSha = (Get-FileHash $patchZip -Algorithm SHA256).Hash.ToLower()
    $patchKB = [math]::Round((Get-Item $patchZip).Length / 1KB, 1)
    Write-Host "Patch pronto: Mono3D_Patch.zip ($patchKB KB)"

    $manifest = [ordered]@{
        version = $tag
        runtime_version = $baseMeta.runtime_version
        base_version = $baseMeta.base_version
        changelog = $Notes
        runtime_asset = "Mono3D_Runtime.zip"
        data_asset = "Mono3D_GameData.zip"
        patch_asset = "Mono3D_Patch.zip"
        runtime_url = $baseMeta.runtime_url
        base_data_url = $baseMeta.base_data_url
        runtime_sha256 = $baseMeta.runtime_sha256
        data_sha256 = $baseMeta.base_data_sha256
        base_data_sha256 = $baseMeta.base_data_sha256
        patch_sha256 = $patchSha
        launcher_version = $launcherVersion
        launcher_asset = "LigaDosBabacas_Launcher.exe"
    }
    $manifestPath = "$stage\release_manifest.json"
    [System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json), $utf8NoBom)

    & node "$launcherRoot\make_delta.cjs" $stage
    if ($LASTEXITCODE) { throw "Falha ao gerar incrementais" }
    $increments = @(Get-ChildItem $stage -Filter 'delta-*.gz' | ForEach-Object { $_.FullName })
    Write-Host "=== 4. Publicando PATCH DELTA $tag ($patchKB KB) no GitHub ($Repo) ==="
    & gh release create $tag `
        $manifestPath `
        $patchZip @increments `
        "$launcherRoot\dist\LigaDosBabacas_Launcher.exe" `
        "$launcherRoot\dist\launcher_config.json" `
        --repo $Repo `
        --title "Liga dos Babacas $tag (Patch Delta $patchKB KB)" `
        --notes $Notes

    if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar patch delta no GitHub!" }
    Write-Host "SUCESSO! Patch Delta $tag ($patchKB KB) publicado em https://github.com/$Repo/releases/tag/$tag"
}
