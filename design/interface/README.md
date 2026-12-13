# Simnac — Protótipo Interativo de Interface (Design Reference)

**Autor:** Felipe Lelis  
**Data:** 2026-12-13

Este diretório contém o protótipo visual interativo de alta fidelidade da interface desktop Windows 11 (Fluent Design 2 / WinUI 3) do projeto **Simnac**, utilizado como especificação visual viva para as telas nativas em `src/Simnac.App/`.

## Telas Contempladas

1. **Dashboard (`src/components/simnac/Dashboard.tsx`):** 4 KPIs executivos, funil visual da arquitetura em 3 camadas, gráfico de distribuição tributária e histórico recente de lotes.
2. **Triagem Offline (`src/components/simnac/Triagem.tsx`):** seleção de lote e `Simples.zip`, presets de validade do cache (30/60/90 dias), simulação das 3 etapas de triagem e resumo comparativo.
3. **Motor WebView2 (`src/components/simnac/Motor.tsx`):** barra de comando com indicadores de limpeza de cookie HTTP 431 e cadência (jitter 3–7s), alerta `InfoBar` do Modo Copiloto para hCaptcha, visualização do portal da Receita Federal e fila ao vivo em split 70/30.
4. **Cache Local (`src/components/simnac/Cache.tsx`):** busca textual, chips de filtro rápido e tabela corporativa com preservação de zeros à esquerda e exemplo de CNPJ alfanumérico.
5. **Configurações (`src/components/simnac/Config.tsx`):** cartões agrupados no padrão Windows 11 Settings, seletor de tema Claro/Escuro/Sistema e caminhos locais com cópia rápida.

## Como Executar Localmente

```bash
cd design/interface
npm install
npm run dev
```

*(Também compatível com `bun install && bun run dev`).*
