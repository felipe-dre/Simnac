# Arquivo Histórico de Planos Concluídos — Simnac

**Criado por:** [Felipe S] — 2026-12-13

Este arquivo armazena planos técnicos finalizados rotacionados a partir de `docs/02_PLANEJAMENTO.md` ao encerramento de cada fase ou sprint.

---

## Fase 1 — Fundação & Governança (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Objetivo
Estabelecer toda a fundação estrutural, documental, multiplataforma e de CI/CD do repositório **Simnac**, permitindo desenvolvimento contínuo entre macOS Pessoal, Windows Pessoal e execução no Windows Corporativo.

### Entregas Concluídas
1. **Documentação (`docs/`):**
   - `docs/00_REGRAS_E_PADROES.md`
   - `docs/01_ARQUITETURA.md`
   - `docs/02_PLANEJAMENTO.md`
   - `docs/03_STATUS_ATUAL.md`
   - `docs/04_DECISOES_TECNICAS.md`
   - `docs/historico/CHANGELOG_ARQUIVO.md`
   - `docs/historico/PLANOS_CONCLUIDOS.md`
2. **Raiz, Scripts e CI/CD:**
   - `.gitignore` e `README.md`
   - `scripts/selectors.json` e `scripts/receita_simples.js`
   - `.github/workflows/build-windows.yml`
3. **Solução e Projetos .NET 8:**
   - `Simnac.sln`
   - `src/Simnac.Core/Simnac.Core.csproj` (`net8.0`) com `Models/`, `Data/`, `Services/`, `Interfaces/`
   - `src/Simnac.App/Simnac.App.csproj` (WinUI 3 Unpackaged `net8.0-windows10.0.19041.0`) com `Views/`, `ViewModels/`, `Services/`, `Assets/`
   - `tests/Simnac.Tests/Simnac.Tests.csproj` (xUnit `net8.0`) com testes iniciais de normalização de CNPJ

### Critérios de Aceite Verificados
- Estrutura de pastas rigorosamente alinhada ao desenho arquitetural do projeto.
- `Simnac.Core` e `Simnac.Tests` isolados para `net8.0` multiplataforma.
- `Simnac.App` configurado com `<WindowsPackageType>None</WindowsPackageType>`, `<UseWinUI>true</UseWinUI>` e exclusivamente namespaces `Microsoft.UI.Xaml`.
- Workflow `.github/workflows/build-windows.yml` configurado para validar solução e testes em `windows-latest`.

---

## Fase 2 — Motor Offline (`Simnac.Core` + `Simnac.Tests`) (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Adicionada pasta local `Temp/` ao `.gitignore` e mapeado o formato real do `Simples.zip` (`F.K03200$W.SIMPLES.CSV.*`, 7 colunas `;`, aspas duplas, `ISO-8859-1`).
- Implementados modelos de domínio, contratos (`Interfaces/`) e serviços multiplataforma (`net8.0`) em `Simnac.Core`:
  - `DuckDbTriagemOfflineService` (Camada 1 com cache de extração do `.zip`, `read_csv` `latin-1` e `read_parquet`).
  - `SqliteCacheRepository` (Camada 2 em WAL mode com `empresas_cache`, `lotes` e `itens_fila`).
  - `LoteImporterService` (CSV, TXT e XLSX via `ClosedXML`), `OrquestradorTriagemService`, `ResultadoReceitaParser`, `ExportadorResultadosService` e `FileLoggerService`.
- Criados 6 arquivos de testes unitários xUnit em `tests/Simnac.Tests/`.

---

## Fase 3 — Interface Moderna (`Simnac.App` — WinUI 3) (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Shell `MainWindow` em WinUI 3 Unpackaged com `NavigationView`, `MicaBackdrop` e troca de tema Claro/Escuro/Sistema.
- Serviços de UI: `AppSettingsService`, `FilePickerService` (compatível com `InitializeWithWindow`), `AppServices`.
- Views XAML e ViewModels `CommunityToolkit.Mvvm`: `DashboardPage`, `TriagemPage`, `MotorWebViewPage`, `CachePage` e `ConfiguracoesPage`.

---

## Fase 4 — Motor WebView2 & Modo Copiloto (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Expandido `scripts/receita_simples.js` com `submitConsulta`, `hasResultLoaded`, `detectCaptcha`, `fillCnpj` (como string) e `extractResult`.
- Implementado `ReceitaWebViewService` em `src/Simnac.App/Services/ReceitaWebViewService.cs` com:
  - Remoção explícita do cookie `.AspNetCore.Mvc.CookieTempDataProvider` via `CoreWebView2CookieManager` entre consultas (mitigação HTTP 431);
  - Pausas aleatórias com jitter configurável;
  - Modo Copiloto: detecção de hCaptcha, alerta visual (`InfoBar`) + sonoro (`MessageBeep`), pausa automática e retomada ao carregar resultado;
  - Persistência imediata no cache SQLite e atualização de `itens_fila`.
- Conectada `MotorWebViewPage.xaml.cs` ao motor com pausa/cancelamento seguro.

---

## Fase 5 — Exportação & Polimento (Escopo macOS concluído em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Exportação CSV (UTF-8 com BOM) e Excel `.xlsx` (`ClosedXML`, colunas CNPJ forçadas como texto `@`) integradas à tela `MotorWebViewPage`.
- Logger diário local (`FileLoggerService`) gravando em `%LOCALAPPDATA%\Simnac\logs\`.
- Script portátil `scripts/publish-windows-x64.ps1` e job de publicação Unpackaged (`Simnac-win-x64-unpackaged`) adicionados ao `.github/workflows/build-windows.yml`.

---

## Fase 5.1 — Integração do Protótipo de Interface e Refinamento Visual WinUI 3 (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Protótipo visual de `Temp/Interface` copiado e higienizado em `design/interface/` sob autoria de **Felipe Lelis** (sem dependências proprietárias externas; `vite.config.ts` convertido para plugins oficiais Vite + React + Tailwind v4 + TanStack Start).
- Logotipo oficial copiado para `src/Simnac.App/Assets/simnac-logo.svg`.
- Shell e todas as 5 páginas WinUI 3 (`MainWindow`, `DashboardPage`, `TriagemPage`, `MotorWebViewPage`, `CachePage`, `ConfiguracoesPage`) e respectivos ViewModels atualizados para espelhar fielmente o layout aprovado.
- Documentação completa atualizada (`01`, `02`, `03`, `05`, `06`, `README.md` e `.gitignore`).

---

## Fase 5.2 — Renomeação Global para Simnac (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Solução, projetos, pastas e arquivos renomeados integralmente para **Simnac** (`Simnac.sln`, `src/Simnac.Core`, `src/Simnac.App`, `tests/Simnac.Tests`, `SimnacStoragePaths.cs`, `simnac-logo.svg`, `design/interface/src/components/simnac/`).
- Namespaces, XAML, armazenamento local (`%LOCALAPPDATA%\Simnac\simnac.db`, logs `simnac-*.log`), objeto JS (`window.SimnacReceita`), script PowerShell, workflow CI (`Simnac-win-x64-unpackaged`), protótipo (`simnac-interface`) e toda a documentação migrados sem alterar nenhuma referência fiscal a `Simples` / `Simples.zip`.

---

## Etapas A e B — Validação de Build Windows, Ajustes de UI e Ícone Oficial (Concluídas em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Habilitado `<EnableMsixTooling>true</EnableMsixTooling>` em `src/Simnac.App/Simnac.App.csproj` e `SqliteConnection.ClearAllPools()` nos testes SQLite para compatibilidade plena no Windows.
- Gerados `simnac.ico` e `simnac-icon.png` a partir de `design/interface/Logos/Icone.png` e aplicados ao `.exe`, janela e `NavigationView`.
- Corrigidos `NumberBox` (`SpinButtonPlacementMode="Inline"`), corte horizontal em `ConfiguracoesPage.xaml`, subtítulo truncado em `MainWindow.xaml` e URL oficial HTTPS da Receita Federal (`https://www8.receita.fazenda.gov.br/simplesnacional/aplicacoes.aspx?id=21`).

---

## Etapas C.1 e D — Atualizador Automático do `Simples.zip` e Calibração WebView2 (Concluídas em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Criado `BaseReceitaUpdaterService` com descoberta dinâmica de competência na Receita Federal (`AAAA-MM/`) e fallback automático para Mirror Casa dos Dados (`AAAA-MM-DD/`), streaming de 80 KB para `.part`, validação ZIP, troca atômica e controle de versão na tabela SQLite `base_rfb_versoes`.
- Criados testes unitários mockados em `BaseReceitaUpdaterServiceTests.cs` (21/21 passando).
- Calibrados `scripts/selectors.json` e `scripts/receita_simples.js` para navegar diretamente em `https://consopt.www8.receita.fazenda.gov.br/consultaoptantes`, com seletores reais (`#Cnpj`, `#consultarForm button.btn-verde`) e detecção visual precisa do desafio hCaptcha.

---

## Fase 6 — Experiência Contábil Intuitiva, Extração `+ Mais informações` e Relatórios Personalizáveis (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Captura automática de `+ Mais informações` (`expandMoreInfo` / `hasMoreInfoLoaded`), correção do parser IBS/CBS com base no HTML real da Receita e persistência retrocompatível em `detalhes_json` no SQLite.
- Exportação configurável por colunas (`ExportacaoColunasConfig`) tanto para lotes quanto para base filtrada/completa em **Empresas Consultadas**.
- Redesign contábil sem jargões técnicos, Configurações centralizada em 3 abas (`Pivot`) e nova tela didática `AjudaPage.xaml`.

---

## Fase 6.1 — Barra de Título Dedicada, Notificações Nativas, ETA/Rolagem da Fila e Total da Base Mensal (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Barra de título dedicada de `32px` em `MainWindow.xaml` com cores de botões sincronizadas Claro/Escuro.
- `WindowsNotificationService.cs` (Toast nativo + `FlashWindowEx`) para conclusão de lote e solicitação de captcha.
- Estimativa de tempo (ETA) e atualização *in-place* da fila (`FilaLiveItem`) sem resetar a rolagem, além da contagem rápida em streaming da Base Mensal da Receita (`base_rfb_versoes.total_registros`) exibida na Visão Geral.

---

## Fase 7 — Instalador Profissional com Auto-Update (Velopack) e Guia Corporativo (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Integrado `Velopack` (`1.2.161`) em `Simnac.App` (`Program.cs`, `AppUpdateService.cs`, card em Configurações) com suporte a GitHub Releases e pasta compartilhada de rede.
- Criado `scripts/build-installer-velopack.ps1` (gerando `Simnac-win-Setup.exe` com atalhos e suporte opcional a `-SignParams`), integrado ao CI `.github/workflows/build-windows.yml` e documentado o guia do Windows Corporativo/TI em `docs/07_GUIA_CONTINUIDADE_WINDOWS.md`.

---

## Fase 8 — Sincronização Compartilhada de Equipe via SharePoint / OneDrive (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Criado `TeamSyncService` com arquivos JSONL imutáveis em `consultas\`, consolidação frequente em `consolidado\` e mesclagem *Last-Write-Wins* no SQLite (`MesclarCacheMaisRecenteAsync` + `sync_arquivos_importados`).
- Adicionado assistente de 1ª abertura, `FolderPicker`, card de gerenciamento em Configurações, `scripts/criar-estrutura-sharepoint.ps1`, `docs/08_SINCRONIZACAO_SHAREPOINT.md` e testes em `TeamSyncServiceTests.cs`.

---

## Fase 8.1 — Hardening Pragmático de Segurança Corporativa (Concluída em 2026-12-13)

**Responsável:** [Felipe S] — 2026-12-13

### Entregas Concluídas
- Atualizado `SQLitePCLRaw.bundle_e_sqlite3` para `2.1.14` (`0 CVEs`), neutralizada *Formula Injection* na exportação CSV/Excel, restritos domínios do `WebView2`, validado CNPJ em `.jsonl` e adicionado `permissions: contents: read` no CI.
