# Script de automação: publica o exe, gera MSI, gera bundle (.exe) e opcionalmente assina
# Execute a partir da raiz do repositório:
#   Set-ExecutionPolicy -ExecutionPolicy Bypass -Scope Process -Force
#   .\installer\build-and-pack.ps1
# Não coloque senhas/certificados no repositório.

$ErrorActionPreference = 'Stop'

# Diretórios
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$RepoRoot = Resolve-Path "$ScriptDir\.."

# Caminhos dos projetos/artefatos
$AppProj = Join-Path $RepoRoot "DaltonismoFilter\DaltonismoFilter.csproj"
$PublishDir = Join-Path $RepoRoot "DaltonismoFilter\bin\Release\net8.0-windows\win-x64\publish"
$PublishedExe = Join-Path $PublishDir "DaltonismoFilter.exe"

$WixAppProj = Join-Path $ScriptDir "DaltonismoFilter.wixproj"
$AppMsi = Join-Path $ScriptDir "bin\Release\DaltonismoFilter.msi"
$BundleProj = Join-Path $ScriptDir "Bundle.wixproj"
$BundleExe = Join-Path $ScriptDir "bin\Release\DaltonismoFilter-Setup.exe"

Write-Host "Repositório:" $RepoRoot
Write-Host "Projeto da aplicação:" $AppProj
Write-Host "Projeto WiX (MSI):" $WixAppProj
Write-Host "Projeto WiX (Bundle):" $BundleProj
Write-Host ""

# 1) Publicar app como single-file EXE para win-x64 (autocontido)
Write-Host "1) Publicando aplicativo (single-file win-x64)..."
dotnet publish $AppProj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true -o $PublishDir

if (-not (Test-Path $PublishedExe)) {
    Write-Error "Exe publicado não encontrado em: $PublishedExe"
    exit 1
}
Write-Host "Exe publicado:" $PublishedExe
Write-Host ""

# 2) Gerar MSI (WiX project para Product.wxs)
Write-Host "2) Gerando MSI (WiX)..."
msbuild $WixAppProj /t:Build /p:Configuration=Release /p:Platform=x64 /v:m

if (-not (Test-Path $AppMsi)) {
    Write-Error "MSI não encontrado em: $AppMsi"
    exit 1
}
Write-Host "MSI gerado:" $AppMsi
Write-Host ""

# 3) Copiar MSI para a raiz do bundle (Bundle.wxs referencia 'DaltonismoFilter.msi')
$BundleMsiTarget = Join-Path $ScriptDir "DaltonismoFilter.msi"
Write-Host "3) Copiando MSI para pasta do bundle:" $BundleMsiTarget
Copy-Item $AppMsi -Destination $BundleMsiTarget -Force

if (-not (Test-Path $BundleMsiTarget)) {
    Write-Error "Falha ao copiar MSI para: $BundleMsiTarget"
    exit 1
}
Write-Host "MSI copiado com sucesso."
Write-Host ""

# 4) Gerar bundle (.exe)
Write-Host "4) Gerando bundle (.exe) com Bundle.wixproj..."
msbuild $BundleProj /t:Build /p:Configuration=Release /p:Platform=x64 /v:m

if (-not (Test-Path $BundleExe)) {
    Write-Error "Bundle (.exe) não encontrado em: $BundleExe"
    exit 1
}
Write-Host "Bundle gerado:" $BundleExe
Write-Host ""

# 5) Assinatura opcional: se variáveis de ambiente estiverem definidas, chama sign-exe.ps1
if ($env:SIGN_PFX_PATH -or $env:SIGN_CERT_SUBJECT) {
    Write-Host "5) Assinando bundle (variáveis de ambiente detectadas)..."
    $signScript = Join-Path $ScriptDir "sign-exe.ps1"
    if (-not (Test-Path $signScript)) {
        Write-Warning "sign-exe.ps1 não encontrado em: $signScript. Pule a assinatura manualmente."
    }
    else {
        & $signScript -ExePath $BundleExe
    }
}
else {
    Write-Host "5) Assinatura não configurada. Para assinar, defina SIGN_PFX_PATH+SIGN_PFX_PASSWORD ou SIGN_CERT_SUBJECT e reexecute sign-exe.ps1."
}

Write-Host ""
Write-Host "Fluxo concluído com sucesso. Bundle final:" $BundleExe
