# Script de publicação portátil (WinUI 3 Unpackaged x64) para Windows Corporativo
# Autor: [Felipe S] — 2026-12-13
# Uso no Windows: pwsh -ExecutionPolicy Bypass -File .\scripts\publish-windows-x64.ps1

param(
    [string]$OutputDir = ".\publish\Simnac-win-x64"
)

$ErrorActionPreference = "Stop"

Write-Host "Restaurando solução Simnac..." -ForegroundColor Cyan
dotnet restore .\Simnac.sln

Write-Host "Executando testes unitários (Simnac.Tests)..." -ForegroundColor Cyan
dotnet test .\tests\Simnac.Tests\Simnac.Tests.csproj -c Release

Write-Host "Publicando Simnac.App (WinUI 3 Unpackaged Self-Contained x64)..." -ForegroundColor Cyan
dotnet publish .\src\Simnac.App\Simnac.App.csproj `
    -c Release `
    -p:Platform=x64 `
    -r win-x64 `
    --self-contained true `
    -p:WindowsPackageType=None `
    -p:WindowsAppSDKSelfContained=true `
    -o $OutputDir

Write-Host "Publicação concluída em: $OutputDir" -ForegroundColor Green
Write-Host "Execute $OutputDir\Simnac.App.exe em qualquer Windows 10/11 x64 sem necessidade de MSIX." -ForegroundColor Green
