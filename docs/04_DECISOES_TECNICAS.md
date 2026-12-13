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
