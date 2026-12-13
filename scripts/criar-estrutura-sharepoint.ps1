# Script para criar a estrutura pronta da pasta compartilhada do Simnac para arrastar ao SharePoint
# Autor: [Felipe S] — 2026-12-13
# Uso no Windows Corporativo:
#   powershell -ExecutionPolicy Bypass -File .\scripts\criar-estrutura-sharepoint.ps1
#   (ou informe um destino: -Destino "C:\Users\SeuUsuario\Desktop")

param(
    [string]$Destino = (Join-Path ([Environment]::GetFolderPath("Desktop")) "BaseSimnac")
)

$ErrorActionPreference = "Stop"

$subpastas = @(
    "base_mensal",
    "consultas",
    "consolidado",
    "atualizacoes"
)

New-Item -ItemType Directory -Path $Destino -Force | Out-Null
foreach ($sub in $subpastas) {
    $caminhoSub = Join-Path $Destino $sub
    New-Item -ItemType Directory -Path $caminhoSub -Force | Out-Null
    # Arquivo .keep garante que o SharePoint crie mesmo pastas inicialmente vazias ao arrastar pelo navegador
    $placeholder = Join-Path $caminhoSub "NAO_REMOVER_ESTRUTURA.txt"
    if (-not (Test-Path $placeholder)) {
        Set-Content -Path $placeholder -Encoding UTF8 -Value "Pasta gerenciada automaticamente pelo Simnac ($sub). Nao remova esta pasta."
    }
}

$leiaMe = @"
SIMNAC — PASTA COMPARTILHADA DA EQUIPE (SHAREPOINT / ONEDRIVE)
==============================================================

Como publicar no SharePoint:
1. Arraste esta pasta 'BaseSimnac' inteira para a biblioteca de documentos da sua equipe no SharePoint.
2. Em cada computador do time, abra o SharePoint no navegador, entre em 'BaseSimnac' e clique em 'Sincronizar' (OneDrive).
3. Instale e abra o Simnac: na primeira abertura, clique em 'Selecionar Pasta do SharePoint' e escolha a pasta 'BaseSimnac' sincronizada no seu PC.

O que fica em cada subpasta:
- base_mensal\   : Arquivo mensal Simples.zip da Receita Federal (1 pessoa baixa 1x/mes e todos aproveitam).
- consultas\     : Lotes recentes consultados por cada pessoa (arquivos unicos imutaveis por data/hora/usuario).
- consolidado\   : Base consolidada automaticamente pelo Simnac (reune os arquivos de consultas\ sem conflito).
- atualizacoes\  : Instalador Simnac-win-Setup.exe e feed Velopack (releases.win.json + .nupkg) para auto-update do time.

IMPORTANTE:
- Nao renomeie nem edite manualmente os arquivos .jsonl dentro de 'consultas\' e 'consolidado\'.
"@

Set-Content -Path (Join-Path $Destino "LEIA-ME.txt") -Encoding UTF8 -Value $leiaMe

Write-Host ""
Write-Host "Estrutura pronta criada com sucesso em:" -ForegroundColor Green
Write-Host "  $Destino" -ForegroundColor Yellow
Write-Host ""
Write-Host "Proximo passo: arraste a pasta 'BaseSimnac' inteira para dentro da biblioteca de documentos do SharePoint." -ForegroundColor Cyan
