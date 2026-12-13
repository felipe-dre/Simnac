# Arquitetura Técnica — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-13 — [Felipe S]

---

## 1. Visão Geral

O **Simnac** é um aplicativo desktop nativo para Windows (WinUI 3 + WebView2) desenhado para consultar em larga escala (3.000 a 5.000 CNPJs/mês) o enquadramento no **Simples Nacional** e a opção pelo **Regime Regular de IBS/CBS** (Reforma Tributária) diretamente no portal oficial da Receita Federal, sem dependência de APIs pagas.

Para reduzir drasticamente o volume de requisições online e mitigar bloqueios, o sistema adota uma **Arquitetura Híbrida em 3 Camadas**.

---

## 2. Fluxo de Dados em 3 Camadas

```text
[Planilha / CSV de Entrada]
            │
            ▼
┌──────────────────────────────────────────────────────────┐
│ Camada 1 — Triagem Offline (DuckDB.NET + Simples.zip)    │
│ • Lê base pública da Receita (>50M linhas, ISO-8859-1)   │
│ • Cruza CNPJ Básico (8 chars TEXT) em segundos           │
│ • Descarta Lucro Real, Lucro Presumido e MEI             │
│ • Encaminha Simples = 'S' e (opcional) não encontrados   │
└──────────────────────────────────────────────────────────┘
            │
            ▼
┌──────────────────────────────────────────────────────────┐
│ Camada 2 — Cache Local (SQLite)                          │
│ • Verifica histórico de consultas válidas (30/60/90 d)   │
│ • Reaproveita resultados dentro da janela de validade    │
│ • Enfileira apenas CNPJs vencidos ou inéditos            │
└──────────────────────────────────────────────────────────┘
            │
            ▼
┌──────────────────────────────────────────────────────────┐
│ Camada 3 — Motor Nativo (WinUI 3 + WebView2 Copiloto)    │
│ • Carrega scripts/receita_simples.js e selectors.json    │
│ • Limpa cookie .AspNetCore.Mvc.CookieTempDataProvider    │
│ • Aplica pausas aleatórias (jitter 3s a 7s)              │
│ • Detecta hCaptcha -> pausa, alerta usuário e retoma     │
│ • Grava resultado (Simples + IBS/CBS) no SQLite          │
└──────────────────────────────────────────────────────────┘
            │
            ▼
[Exportação Consolidada CSV / Excel]
```

---

## 3. Detalhamento das Camadas

### 3.1. Camada 1 — Triagem Offline (`Simnac.Core.Data`)
- **Fonte de dados:** Arquivo mensal público `Simples.zip` da Receita Federal (ou equivalente em Parquet, como CNPJ Aberto / Casa dos Dados), agora com **descoberta automática e download resiliente via `BaseReceitaUpdaterService`** (fonte primária `arquivos.receitafederal.gov.br` em `AAAA-MM/` com fallback automático para o Mirror Casa dos Dados em `AAAA-MM-DD/`, streaming com buffer de 80 KB para `.part`, validação ZIP e gravação em `%LOCALAPPDATA%\Simnac\base_rfb\Simples.zip`).
- **Layout verificado do `Simples.zip` real (`Temp/Simples.zip`):**
  - Arquivo compactado (~300 MB) contendo um único arquivo interno no padrão `F.K03200$W.SIMPLES.CSV.Dxxxxx` (~3,23 GB descompactado);
  - Mais de 50 milhões de registros, 7 colunas **sem cabeçalho**, delimitador `;`, valores entre aspas duplas `"..."`, codificação `ISO-8859-1`;
  - Coluna 1: **CNPJ Básico (8 dígitos)** — lida estritamente como `VARCHAR`/`TEXT` para preservar zeros à esquerda e suportar o CNPJ alfanumérico.
  - Colunas subsequentes: opção pelo Simples (`S`/`N`), data de opção (`YYYYMMDD`/`00000000`), data de exclusão, opção pelo MEI (`S`/`N`), data opção MEI, data exclusão MEI.
- **Motor analítico:** `DuckDbTriagemOfflineService` (`DuckDB.NET.Data.Full`) realiza extração com cache local em `%LOCALAPPDATA%\Simnac\base_rfb\` (reaproveitando o arquivo extraído enquanto o `.zip` não mudar) e executa junção streaming em paralelo contra tabela temporária de CNPJs básicos.
- **Regra de filtragem:**
  - Empresas confirmadas como não optantes pelo Simples ou enquadradas como MEI são classificadas offline e barradas da fila web.
  - Empresas com `Simples = 'S'` (e não MEI) seguem para a Camada 2.
  - Empresas ausentes na base mensal podem ser opcionalmente incluídas na fila para cobrir aberturas recentes ocorridas após a data de corte da Receita.

### 3.2. Camada 2 — Cache Local e Filas (`Simnac.Core.Data`)
- **Banco:** SQLite via `Microsoft.Data.Sqlite` armazenado localmente no perfil do usuário (`%LOCALAPPDATA%\Simnac\simnac.db` no Windows).
- **Entidades previstas:**
  - `Lotes`: metadados do lote importado (arquivo origem, data, totais de triagem).
  - `EmpresasCache`: CNPJ completo (14 chars `TEXT`), CNPJ básico (8 chars `TEXT`), razão social (se disponível), status Simples Nacional, status Regime Regular IBS/CBS, origem do resultado (`Offline` ou `ReceitaWeb`), data da última verificação.
  - `ItensFila`: relacionamento lote ↔ CNPJ com estado (`Pendente`, `EmConsulta`, `AguardandoCaptcha`, `Concluido`, `Erro`), número de tentativas e mensagem de erro.
  - `base_rfb_versoes`: controle de versão local da base `Simples.zip` baixada (competência `AAAA-MM`, pasta original, fonte, data/hora UTC, tamanho em bytes e caminho do arquivo).
- **Janela de validade:** Configurável pelo usuário (padrão 30, 60 ou 90 dias). CNPJs com consulta válida dentro da janela são respondidos diretamente pelo cache.

### 3.3. Camada 3 — Motor de Consulta WebView2 (`Simnac.App.Services`)
- **Alvo:** Portal oficial da Receita Federal (`https://www8.receita.fazenda.gov.br/simplesnacional/aplicacoes.aspx?id=21`).
- **Controle nativo:** `Microsoft.Web.WebView2` embarcado no WinUI 3, evitando flags típicas de drivers automatizados (`navigator.webdriver`).
- **Higienização de Cookies (Mitigação HTTP 431):** Antes de cada nova consulta na fila, o serviço remove explicitamente o cookie `.AspNetCore.Mvc.CookieTempDataProvider` via `CoreWebView2CookieManager`, evitando o acúmulo de cabeçalhos que provoca erro `HTTP 431 - Request Header Fields Too Large`.
- **Cadência humanizada:** Intervalo aleatório com jitter (ex.: 3 a 7 segundos) entre submissões.
- **Modo Copiloto:** Monitoramento contínuo do DOM pelo script externo; quando um desafio hCaptcha ou validação humana é detectado, o motor pausa o avanço da fila, sinaliza visual e sonoramente o operador e retoma automaticamente assim que a página de resultado é carregada.
- **Desacoplamento de scripts:** `scripts/receita_simples.js` e `scripts/selectors.json` são lidos em tempo de execução a partir do diretório de saída da aplicação, permitindo atualizar seletores sem nova compilação.

---

## 4. Estrutura da Solução .NET

| Projeto / Pasta | Tecnologia / Target | Responsabilidade | Executa no macOS? |
| :--- | :--- | :--- | :--- |
| `src/Simnac.Core` | `net8.0` | Modelos, interfaces, DuckDB, SQLite, importação/exportação e lógica de fila | Sim |
| `src/Simnac.App` | `net8.0-windows10.0.19041.0` | Interface WinUI 3 (Unpackaged), ViewModels MVVM, serviço WebView2 | Não (validado via CI Windows) |
| `tests/Simnac.Tests` | `net8.0` | Testes unitários (xUnit) para regras do `Simnac.Core` | Sim |
| `design/interface` | React + Vite + Tailwind v4 | Protótipo visual interativo (autoria Felipe Lelis) que guia o design Fluent 2 do `Simnac.App` | Sim |
