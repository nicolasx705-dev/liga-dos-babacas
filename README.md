# Liga dos Babacas (Mono3D Online) — Launcher Oficial

Launcher leve (~39 KB) com **auto-atualização por Patch Delta** direta pelo GitHub Releases.

## Como instalar e jogar (para amigos)

1. Acesse a aba **[Releases (Última Versão)](https://github.com/nicolasx705-dev/liga-dos-babacas/releases/latest)**.
2. Baixe apenas o arquivo **`LigaDosBabacas_Launcher.exe`** (~39 KB) e coloque em uma pasta (ex: `C:\Jogos\LigaDosBabacas`).
3. Abra **`LigaDosBabacas_Launcher.exe`**:
   - Na **1ª vez**, ele baixa automaticamente o motor (`Mono3D_Runtime.zip`) e os arquivos base (`Mono3D_GameData.zip`).
   - Nas **próximas atualizações**, ele detecta a versão nova sozinho e baixa **apenas o patch delta (`Mono3D_Patch.zip`, ~50 KB – 2 MB)** em segundos — sem baixar o jogo inteiro de novo!
4. Clique em **JOGAR**!

## Como jogar online (3v3)

- **Com Radmin VPN (recomendado — menor ping em UDP puro):** o Host clica em `JOGAR ONLINE -> CRIAR SALA DIRETA (RADMIN / LAN)` e passa o IP `26.x.x.x` para os amigos.
- **Sem Radmin (túnel automático na porta 443):** o Host clica em `JOGAR ONLINE -> CRIAR SALA ONLINE (SEM RADMIN)` e passa o código `pg-...` gerado em ~2 segundos.

## Como publicar atualizações (dev)

- **Patch rápido (padrão — segundos, só arquivos modificados):**
  ```powershell
  .\publish_release.ps1 -Version "v1.1.1" -Notes "Ajuste de balanceamento e colisões"
  ```
- **Nova Base completa (apenas quando trocar motor ou mudar muitos assets pesados):**
  ```powershell
  .\publish_release.ps1 -Version "v1.2.0" -Base -Notes "Nova base completa"
  ```
