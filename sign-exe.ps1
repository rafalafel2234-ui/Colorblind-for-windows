# Script para assinar o instalador gerado pelo WiX
# Uso (recomendado): definir as variáveis de ambiente SIGN_PFX_PATH e SIGN_PFX_PASSWORD
# Ex.: $env:SIGN_PFX_PATH = 'C:\secure\cert.pfx'; $env:SIGN_PFX_PASSWORD = '...'; .\sign-exe.ps1

param(
    [string]$ExePath = '.\bin\Release\DaltonismoFilter-Setup.exe',
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

Write-Host "Resolver caminho do executável:" $ExePath
$exe = Resolve-Path $ExePath -ErrorAction Stop

# Preferência: PFX via variável de ambiente
$pfx = $env:SIGN_PFX_PATH
$pfxPassword = $env:SIGN_PFX_PASSWORD
$certSubject = $env:SIGN_CERT_SUBJECT

if (-not (Get-Command signtool.exe -ErrorAction SilentlyContinue)) {
    Write-Error "signtool não encontrado no PATH. Instale o Windows SDK ou adicione signtool.exe ao PATH."
    exit 1
}

if ($pfx) {
    if (-not (Test-Path $pfx)) {
        Write-Error "Arquivo PFX não encontrado em: $pfx"
        exit 1
    }
    if (-not $pfxPassword) {
        Write-Error "Variável de ambiente SIGN_PFX_PASSWORD não definida."
        exit 1
    }

    Write-Host "Assinando com PFX: $pfx"
    # Assinar com PFX (arquivo)
    signtool sign /f "C:\caminho\para\cert.pfx" /p "senhaPfx" /tr http://timestamp.digicert.com /td SHA256 /fd SHA256 ".\installer\bin\Release\DaltonismoFilter-Setup.exe"
}
elseif ($certSubject) {
    Write-Host "Assinando com certificado no repositório de certificados (subject): $certSubject"
    # Assinar com certificado no repositório (subject)
    signtool sign /n "Nome do Certificado" /s My /tr http://timestamp.digicert.com /td SHA256 /fd SHA256 ".\installer\bin\Release\DaltonismoFilter-Setup.exe"
}
else {
    Write-Error "Nenhum certificado configurado. Defina SIGN_PFX_PATH+SIGN_PFX_PASSWORD ou SIGN_CERT_SUBJECT nas variáveis de ambiente."
    exit 1
}

Write-Host "Verificando assinatura..."
# Verificar assinatura
signtool verify /pa /v $exe.Path

Write-Host "Concluído."# Script para assinar o instalador gerado pelo WiX
# Uso (recomendado): definir as variáveis de ambiente SIGN_PFX_PATH e SIGN_PFX_PASSWORD
# Ex.: $env:SIGN_PFX_PATH = 'C:\secure\cert.pfx'; $env:SIGN_PFX_PASSWORD = '...'; .\sign-exe.ps1

param(
    [string]$ExePath = '.\bin\Release\DaltonismoFilter-Setup.exe',
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

Write-Host "Resolver caminho do executável:" $ExePath
$exe = Resolve-Path $ExePath -ErrorAction Stop

# Preferência: PFX via variável de ambiente
$pfx = $env:SIGN_PFX_PATH
$pfxPassword = $env:SIGN_PFX_PASSWORD
$certSubject = $env:SIGN_CERT_SUBJECT

if (-not (Get-Command signtool.exe -ErrorAction SilentlyContinue)) {
    Write-Error "signtool não encontrado no PATH. Instale o Windows SDK ou adicione signtool.exe ao PATH."
    exit 1
}

if ($pfx) {
    if (-not (Test-Path $pfx)) {
        Write-Error "Arquivo PFX não encontrado em: $pfx"
        exit 1
    }
    if (-not $pfxPassword) {
        Write-Error "Variável de ambiente SIGN_PFX_PASSWORD não definida."
        exit 1
    }

    Write-Host "Assinando com PFX: $pfx"
    & signtool sign /f $pfx /p $pfxPassword /tr $TimestampUrl /td SHA256 /fd SHA256 $exe.Path
}
elseif ($certSubject) {
    Write-Host "Assinando com certificado no repositório de certificados (subject): $certSubject"
    & signtool sign /n $certSubject /s My /tr $TimestampUrl /td SHA256 /fd SHA256 $exe.Path
}
else {
    Write-Error "Nenhum certificado configurado. Defina SIGN_PFX_PATH+SIGN_PFX_PASSWORD ou SIGN_CERT_SUBJECT nas variáveis de ambiente."
    exit 1
}

Write-Host "Verificando assinatura..."
& signtool verify /pa /v $exe.Path

Write-Host "Concluído."