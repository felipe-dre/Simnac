# Decisões Técnicas (ADRs) — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13

---

## ADR-001: Arquitetura Híbrida em 3 Camadas (DuckDB + SQLite + WebView2)
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Consultar de 3.000 a 5.000 CNPJs por mês diretamente no portal web da Receita Federal gera alto risco de bloqueios, lentidão operacional e sobrecarga de desafios hCaptcha, sem orçamento para APIs pagas.
- **Decisão:** Adotar triagem offline em massa via DuckDB.NET sobre a base pública mensal da Receita (`Simples.zip`/Parquet), combinada com cache local em SQLite (validade configurável de 30/60/90 dias) e consulta online via WebView2 apenas para o subconjunto residual de optantes do Simples (e opcionalmente CNPJs ausentes da base).
- **Consequências:** Redução drástica no número de consultas web e execução da triagem de milhões de registros em poucos segundos. Exige atualização mensal opcional do arquivo `Simples.zip` pelo operador.

---

## ADR-002: WinUI 3 em Modo Unpackaged e Self-Contained
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** O aplicativo precisa rodar tanto em máquinas Windows pessoais quanto em estações corporativas com políticas restritas, onde certificados MSIX autoassinados e instalações via Microsoft Store costumam ser bloqueados.
- **Decisão:** Configurar `Simnac.App` em .NET 8 com `<WindowsPackageType>None</WindowsPackageType>` e `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`, gerando um executável padrão `.exe`.
- **Consequências:** Distribuição simples por pasta/ZIP no ambiente corporativo, sem dependência de empacotamento MSIX. O tamanho da pasta publicada aumenta ligeiramente por embutir o runtime do Windows App SDK.

---

## ADR-003: Desacoplamento Multiplataforma (`Simnac.Core` vs `Simnac.App`)
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Parte significativa do desenvolvimento ocorre em macOS, onde o compilador XAML do WinUI 3 não é suportado nativamente.
- **Decisão:** Isolar toda a lógica de domínio, triagem DuckDB, cache SQLite, importação/exportação e contratos em `Simnac.Core` (`net8.0`), testado por `Simnac.Tests` (`net8.0`). A validação contínua de `Simnac.App` ocorre no Windows pessoal e via GitHub Actions (`windows-latest`).
- **Consequências:** Desenvolvimento ágil e testável no macOS com garantia automática de integridade do build WinUI 3 a cada `push`.

---

## ADR-004: CNPJ Sempre Tratado como Texto (`string`/`TEXT`)
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** CNPJs possuem zeros à esquerda significativos e passarão a adotar formato alfanumérico conforme cronograma da Receita Federal.
- **Decisão:** Proibir o uso de tipos numéricos (`int`, `long`) para armazenar ou indexar CNPJ Completo (14 caracteres) ou CNPJ Básico (8 caracteres) no C#, DuckDB e SQLite.
- **Consequências:** Preservação exata de zeros à esquerda e prontidão nativa para o padrão alfanumérico futuro.

---

## ADR-005: Scripts Externos e Higienização de Cookie no WebView2
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Alterações pontuais no HTML do portal da Receita Federal não devem exigir recompilação do executável, e consultas sequenciais no portal acumulam o cookie `.AspNetCore.Mvc.CookieTempDataProvider`, causando falhas `HTTP 431`.
- **Decisão:** Manter `scripts/receita_simples.js` e `scripts/selectors.json` fora do código compilado (carregados em runtime) e limpar explicitamente o cookie `.AspNetCore.Mvc.CookieTempDataProvider` via `CoreWebView2CookieManager` entre consultas.
- **Consequências:** Manutenção rápida de seletores em campo e eliminação de erros `HTTP 431` em lotes longos.

---

## ADR-006: Descoberta Dinâmica, Fallback de Mirror e Controle de Versão do `Simples.zip`
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Baixar manualmente ~310 MB todos os meses no portal de Dados Abertos da Receita Federal gera atrito operacional, além de o servidor oficial sofrer instabilidades periódicas (HTTP 5xx/403 e timeouts).
- **Decisão:** Implementar `BaseReceitaUpdaterService` em `Simnac.Core` com descoberta dinâmica de pastas (`AAAA-MM/` na Receita Federal e fallback automático `AAAA-MM-DD/` no Mirror Casa dos Dados), streaming com buffer de 80 KB para `.part`, validação ZIP antes do rename atômico e persistência da competência canônica (`AAAA-MM`) na tabela SQLite `base_rfb_versoes`.
- **Consequências:** Atualização com um clique na interface WinUI 3, baixo consumo de RAM, proteção contra arquivos corrompidos e eliminação de downloads duplicados quando a base já está atualizada.

---

## ADR-007: Instalador por Usuário com Auto-Update via Velopack
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Distribuir uma pasta `.zip` com dezenas de DLLs exige passos manuais difíceis para usuários de contabilidade, além de dificultar a entrega de correções de seletores ou novas funcionalidades. Por outro lado, máquinas corporativas bloqueiam instaladores que exigem privilégios de administrador ou certificados MSIX.
- **Decisão:** Adotar **Velopack** (`1.2.161`) sobre o build WinUI 3 Unpackaged Self-Contained (`win-x64`), gerando `Simnac-win-Setup.exe` com instalação por usuário (`%LOCALAPPDATA%`), criação automática de atalhos (`Desktop` e `StartMenuRoot`) e `AppUpdateService` compatível tanto com GitHub Releases quanto com pasta compartilhada na rede interna (`SimpleFileSource`).
- **Consequências:** Instalação em um clique sem senha de TI e atualizações transparentes preservando os dados do usuário em `%LOCALAPPDATA%\Simnac\`. Mantém gancho `-SignParams` pronto para futura assinatura com certificado interno da empresa ou Trusted Signing.

---

## ADR-008: Sincronização Compartilhada via SharePoint/OneDrive com Arquivos JSONL Imutáveis
- **Data:** 2026-12-13 — [Felipe S]
- **Status:** Aceita
- **Contexto:** Vários contadores consultam CNPJs simultaneamente em máquinas corporativas sem servidor/banco em nuvem dedicado. Colocar o arquivo SQLite (`simnac.db`) diretamente dentro do OneDrive causaria corrupção e arquivos duplicados de conflito.
- **Decisão:** Manter o SQLite estritamente local em cada PC e sincronizar a equipe por meio de arquivos JSONL imutáveis em uma pasta sincronizada do SharePoint (`consultas\AAAA-MM-DD_HHmmss_USUARIO_HASH.jsonl`), com consolidação frequente em snapshots imutáveis (`consolidado\consolidado_AAAA-MM-DD_HHmmss_HASH.jsonl`), margem de segurança de 2 minutos e mesclagem *Last-Write-Wins* por `ultima_verificacao_utc`.
- **Consequências:** Reaproveitamento integral de consultas entre todo o time com zero conflitos no OneDrive, compartilhamento automático do `Simples.zip` (`base_mensal\`) e possibilidade de distribuir atualizações Velopack via `atualizacoes\`.
