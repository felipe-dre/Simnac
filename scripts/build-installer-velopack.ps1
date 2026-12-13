# Script de geração do instalador profissional Velopack (Simnac-win-Setup.exe) com auto-update
# Autor: [Felipe S] — 2026-12-13
# Uso no Windows: powershell -ExecutionPolicy Bypass -File .\scripts\build-installer-velopack.ps1 -Version 1.0.0

param(
    [string]$Version = "1.0.0",
    [string]$PublishDir = ".\publish\Simnac-win-x64",
    [string]$OutputDir = ".\publish\releases",
    [string]$SignParams = ""
)

$ErrorActionPreference = "Stop"

# Garante dotnet e ferramentas globais (.dotnet\tools) no PATH da sessão atual
$dotnetTools = Join-Path $env:USERPROFILE ".dotnet\tools"
$env:PATH = "C:\Program Files\dotnet;$dotnetTools;" + $env:PATH

Write-Host "1/4 Restaurando solução Simnac..." -ForegroundColor Cyan
dotnet restore .\Simnac.sln
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "2/4 Executando testes unitários (Simnac.Tests)..." -ForegroundColor Cyan
dotnet test .\tests\Simnac.Tests\Simnac.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "3/4 Publicando Simnac.App v$Version (WinUI 3 Unpackaged Self-Contained x64)..." -ForegroundColor Cyan
if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}

dotnet publish .\src\Simnac.App\Simnac.App.csproj `
    -c Release `
    -p:Platform=x64 `
    -r win-x64 `
    --self-contained true `
    -p:WindowsPackageType=None `
    -p:WindowsAppSDKSelfContained=true `
    -p:Version=$Version `
    -o $PublishDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "4/4 Empacotando instalador Velopack (Simnac-win-Setup.exe)..." -ForegroundColor Cyan
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "Instalando ferramenta CLI 'vpk' (Velopack)..." -ForegroundColor Yellow
    dotnet tool install -g vpk --version 1.2.161
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$vpkArgs = @(
    "pack",
    "--packId", "Simnac",
    "--packTitle", "Simnac",
    "--packAuthors", "Felipe S",
    "--packVersion", $Version,
    "--packDir", $PublishDir,
    "--mainExe", "Simnac.App.exe",
    "--icon", ".\src\Simnac.App\Assets\simnac.ico",
    "--outputDir", $OutputDir,
    "--runtime", "win-x64"
)

if (-not [string]::IsNullOrWhiteSpace($SignParams)) {
    $vpkArgs += @("--signParams", $SignParams)
}

& vpk @vpkArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "Instalador gerado com sucesso em: $OutputDir" -ForegroundColor Green
Write-Host "Arquivo principal para distribuir ao time: $OutputDir\Simnac-win-Setup.exe" -ForegroundColor Green
Write-Host "Para auto-update em rede interna, copie todo o conteúdo de '$OutputDir' para a pasta compartilhada configurada em Configurações -> Avançado." -ForegroundColor Gray
