# Status Atual — Simnac

**Última atualização:** 2026-12-17 — [Felipe S]  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir cada fase ou atingir o limite, mover registros antigos para `docs/historico/CHANGELOG_ARQUIVO.md`.

---

## Fase Atual

**Fase 10 (`v1.1.0` — Migração para .NET 10 + Adequação ao Dow DevSecOps C# Coding Guidelines) concluída** → `Instalar-Simnac.exe` (`v1.1.0`) compilado em `.NET 10` e validado com testes unitários.

---

## Em Andamento

- Validação final em ambiente corporativo (`OneDrive - The Dow Chemical Company`).

---

## Concluído (Recente)

- [x] **[Felipe S] (2026-12-17) — Fase 10 (`v1.1.0` — Migração .NET 8 → .NET 10 + Dow DevSecOps C# Coding Guidelines):**
  - **Migração completa para `.NET 10`:** atualizados `Simnac.Core` (`net10.0`), `Simnac.App` (`net10.0-windows10.0.19041.0`), `Simnac.Instalador` (`net10.0-windows`), `Simnac.Tests` (`net10.0`), `.github/workflows/build-windows.yml` (`dotnet-version: 10.0.x`), `Microsoft.Data.Sqlite 10.0.0` e `Microsoft.Extensions.Http 10.0.0`.
  - **Dow DevSecOps C# Coding Guidelines (`docs/GuideLine/`, regras `[01]`–`[37]`):** criado `.editorconfig` na raiz com todas as regras de formatação, chaves Allman, `usings`, modificadores e nomenclatura; implementado **`IHttpClientFactory`** (`[30]`) em `BaseReceitaUpdaterService.cs` e `AppServices.cs`; extraídas constantes nomeadas (`[22]`) em `ReceitaWebViewService.cs`; padronizada 1 instrução por linha (`[01]`) em `CacheViewModel.cs` e alinhado rodapé do instalador (`Simnac 1.1.0 · Desenvolvido por DM&T`).
- [x] **[Felipe S] (2026-12-16) — Fase 9.2 (`v1.0.12` — Consultas Minimizadas sem Throttling, Padronização Full-Width, Colunas Redimensionáveis e Exportação `Simnac_Dataehora`):**
  - **Consultas com janela minimizada (`ReceitaWebViewService.cs`):** inicializado `CoreWebView2Environment` com flags `--disable-background-timer-throttling`, `--disable-backgrounding-occluded-windows`, `--disable-renderer-backgrounding` e `--disable-features=CalculateNativeWinOcclusion`, somado a retentativa automática (até 3x) e inclusão de itens `Erro`/`EmConsulta` ao retomar a fila.
  - **Padronização visual full-width (`DashboardPage`, `TriagemPage`, `CachePage`, `AjudaPage`, `ConfiguracoesPage`, `MotorWebViewPage`):** removidos limites `MaxWidth`, unificado `Padding` e padronizado o banner sólido Dow Blue `#135193` em todas as telas com cabeçalho.
  - **Empresas Consultadas (`CachePage.xaml`/`.cs`, `CacheViewModel.cs`):** adicionados divisores arrastáveis no cabeçalho para redimensionamento horizontal das colunas estilo Excel, busca automática com debounce (250 ms) e removido o botão redundante `Filtrar`.
  - **Visão Geral e Exportação (`DashboardViewModel.cs`, `DashboardPage.xaml`, ViewModels):** corrigida barra de progresso de `Total de CNPJs importados` para `0%` quando não há lote (`FunilImportadosPct`) e padronizado nome dos arquivos exportados para `Simnac_yyyyMMdd_HHmmss`.
- [x] **[Felipe S] (2026-12-16) — Fase 9.1 (`v1.0.10` → `v1.0.11` — Seletores Win32 COM, Exportação Excel na Consulta e Auto-Calibrador Silencioso do Portal):**
  - **Seletores nativos Win32 COM (`FilePickerService.cs`):** substituídos `FolderPicker`, `FileOpenPicker` e `FileSavePicker` WinRT por `IFileOpenDialog` e `IFileSaveDialog` nativos (com fallback seguro), corrigindo **Selecionar Pasta**, **Escolher Planilha**, **Procurar Base** e **Exportar Excel** no WinUI 3 Unpackaged.
  - **Tela de Consulta na Receita (`MotorWebViewPage.xaml`):** removida a opção **Exportar CSV**, mantendo apenas **Exportar Excel (.xlsx)**.
  - **Auto-ajuste silencioso dos campos do portal (`PortalSelectorCalibratorService.cs`, `WebViewScriptLoader.cs`, `ConfiguracoesPage.xaml` → Avançado):** adicionado calibrador em `WebView2` invisível que acessa `consopt.www8.receita.fazenda.gov.br/consultaoptantes`, inspeciona o DOM real e salva os seletores atualizados em `%LOCALAPPDATA%\Simnac\scripts\selectors.json` (com opção **Restaurar Padrão**).
  - **Botões primários Dow Red (`App.xaml`):** estilo explícito `AccentButtonStyle` em `#E80033` independente da cor de destaque do Windows.
- [x] **[Felipe S] (2026-12-16) — Fase 9 (`v1.0.7` → `v1.0.9` — Identidade Visual Dow, Transparência Windows 11, Refinamento do Instalador e Consolidação da v1.0.6):**
  - **Identidade Visual Dow + Transparência (`App.xaml`, `MainWindow.xaml`, `DashboardPage.xaml`, `TriagemPage.xaml`, `AjudaPage.xaml`):** aplicada paleta oficial *Dow Visual Identity Basics* (**Dow Red `#E80033`**, **Dow Blue `#135193`**, **Dow Teal `#008F8C`**, **Dow Gold `#C88200`**, **Dow Slate `#5B6770`**), banner superior sólido em **Dow Blue `#135193`**, transparência acrílica Windows 11 (`DesktopAcrylicBackdrop`) com menu lateral mais translúcido, cabeçalho lateral limpo (`Simnac / Simples Nacional`) e barra fixa de rodapé (`Desenvolvido por DM&T` à esquerda e `Simnac v1.0.9` à direita).
  - **Assistente de Instalação (`AssistenteInstalacao.cs`):** removidas bordas pretas, textos cortados, setas dos botões e frase de percentual; conteúdo centralizado vertical e horizontalmente com espaçamentos padronizados; assinatura corrigida para `Desenvolvido por DM&T` (`UseMnemonic = false`); detecção automática ampliada (profundidade 4) para os 3 caminhos corporativos `OneDrive - The Dow Chemical Company`.
  - **Consolidação dos itens da v1.0.6:** adicionada fila local resiliente de publicação pendente por equipe (`sync_publicacao_pendente` em `SqliteCacheRepository.cs` + reenvio automático em `AppServices.cs` / `ReceitaWebViewService.cs`), integrado `EstadoBaseSelecionada` em `DashboardViewModel.cs` e `TriagemViewModel.cs` (suporte pleno a `Simples_MM_AAAA.zip` e base compartilhada) e consolidado preset `180d` em Configurações.
  - **Empacotamento `v1.0.9`:** gerados `publish\releases\Instalar-Simnac.exe` e `Simnac-win-Setup.exe` (`v1.0.9`) com **33/33 testes unitários aprovados**.

- [x] **[Felipe S] (2026-12-13) — Fase 8.1 (Hardening Pragmático de Segurança Corporativa):**
  - Atualizado `SQLitePCLRaw.bundle_e_sqlite3` para `2.1.14` em `Simnac.Core.csproj`, zerando vulnerabilidades conhecidas (`GHSA-2m69-gcr7-jv3q` resolvida; `0 CVEs` nos 3 projetos).
  - Adicionada neutralização de *Formula Injection* (`=`, `+`, `-`, `@`) em `ExportadorResultadosService.cs` (CSV e Excel) com teste unitário dedicado (**27/27 testes aprovados**).
  - Adicionada restrição de domínios no `WebView2` (`*.receita.fazenda.gov.br` e `*.hcaptcha.com`) + validação prévia de `selectors.json` em `ReceitaWebViewService.cs`, validação de formato de CNPJ na leitura de `.jsonl` em `TeamSyncService.cs` e `permissions: contents: read` em `.github/workflows/build-windows.yml`.
- [x] **[Felipe S] (2026-12-13) — Fase 8 (Sincronização Compartilhada SharePoint / OneDrive + Consolidação Frequente):**
  - Criados `TeamSyncModels.cs`, `ITeamSyncService.cs` e `TeamSyncService.cs` com arquitetura *Append-Only* (`consultas\`), snapshots imutáveis frequentes (`consolidado\`, margem de 2 min contra delay do OneDrive) e regra *Last-Write-Wins* em `SqliteCacheRepository.cs` (`MesclarCacheMaisRecenteAsync` + tabela `sync_arquivos_importados`).
  - Integrados `FolderPicker`, assistente de 1ª abertura (`MainWindow.xaml.cs`), sincronização automática na abertura do app e antes de analisar planilhas, publicação/consolidação automática ao finalizar ou pausar consultas e card de gerenciamento + botão **Criar Estrutura Pronta para SharePoint** em `ConfiguracoesPage.xaml`.
  - Criados `scripts/criar-estrutura-sharepoint.ps1` e a documentação completa `docs/08_SINCRONIZACAO_SHAREPOINT.md` com o passo a passo para o Windows Corporativo.
  - Adicionados testes unitários em `tests/Simnac.Tests/TeamSyncServiceTests.cs`.

- [x] **[Felipe S] (2026-12-13) — Fase 7 (Instalador Velopack com Auto-Update e Guia Windows Corporativo):**
  - Integrado `Velopack` (`1.2.161`) em `Simnac.App` com ponto de entrada explícito `Program.cs` (`DISABLE_XAML_GENERATED_MAIN` + `VelopackApp.Build().Run()`), `AppUpdateService.cs` (suporte a GitHub Releases e pasta de rede corporativa `\\servidor\...`) e card **Atualização do Aplicativo** em `ConfiguracoesPage.xaml`.
  - Criado `scripts/build-installer-velopack.ps1` (com parâmetro opcional `-SignParams` para assinatura corporativa) e etapa de geração do artefato `Simnac-win-x64-installer` no `.github/workflows/build-windows.yml`.
  - Gerado e validado localmente `publish\releases\Simnac-win-Setup.exe` (atalhos `Desktop` + `StartMenuRoot`, sem exigir admin) com **23/23 testes aprovados**.
  - Documentado em `docs/07_GUIA_CONTINUIDADE_WINDOWS.md` o guia completo para o Windows Corporativo e TI (SmartScreen, CA interna/GPO e auto-update em pasta de rede).

- [x] **[Felipe S] (2026-12-13) — `nuget.config` na raiz do repositório:** adicionada fonte explícita `nuget.org` (`v3`) para garantir `dotnet restore` automático em máquinas com `.NET 8 SDK` no perfil do usuário (Windows Corporativo sem Visual Studio).
- [x] **[Felipe S] (2026-12-13) — Fase 6.1 (Barra de Título Dedicada, Notificações Nativas, ETA/Rolagem da Fila e Total da Base Mensal):**
  - **Barra de título dedicada (`MainWindow.xaml` / `.cs`):** reservada faixa superior de `32px` (`AppTitleBar` + `SetTitleBar`) impedindo qualquer scrollbar de encostar no botão `X`, com cores dos botões `– □ X` sincronizadas nos temas Claro e Escuro.
  - **Notificações nativas (`WindowsNotificationService.cs`):** Toast do Windows App SDK + destaque na barra de tarefas (`FlashWindowEx`) ao finalizar a fila de consultas e ao detectar solicitação de captcha.
  - **ETA e lista estável topo-para-baixo (`MotorWebViewViewModel.cs`, `MotorWebViewPage.xaml`, `ReceitaWebViewService.cs`):** estimativa de tempo antes e durante a consulta + `FilaLiveItem` observável atualizado *in-place* (sem `Clear()`), preservando a rolagem livre do usuário e mantendo o CNPJ atual e os próximos visíveis do topo para baixo.
  - **Total da Base Mensal na Visão Geral (`DuckDbTriagemOfflineService.cs`, `SqliteCacheRepository.cs`, `DashboardPage.xaml`):** contagem rápida em streaming persistida em `base_rfb_versoes.total_registros` e exibida no card da Base Mensal, separada de **Empresas Consultadas (Sua Base)**. Build `Simnac.App` (`x64`) com **0 erros e 0 avisos** e **23/23 testes aprovados**.
- [x] **[Felipe S] (2026-12-13) — Fase 6 (UX Contábil, Extração `+ Mais informações`, Personalização de Planilha e Tela de Ajuda):**
  - **Extração completa da Receita (`+ Mais informações`) + correção IBS/CBS:** adicionados `expandMoreInfo` / `hasMoreInfoLoaded` em `scripts/receita_simples.js` e `scripts/selectors.json`, integração em `ReceitaWebViewService.cs`, novos modelos `DetalhesConsultaPortal.cs` e `ExportacaoColunasConfig.cs`, migração retrocompatível `detalhes_json` em `SqliteCacheRepository.cs` e refatoração do `ResultadoReceitaParser.cs` para ler `Regime Regular do IBS` / `CBS`, Períodos Anteriores, Eventos Futuros e MEI TAC sem falsos positivos.
  - **Exportação personalizável e base filtrada/completa:** `ExportadorResultadosService.cs` agora respeita as colunas escolhidas pelo usuário (`Configurações → Personalizar Planilha`) tanto para lotes quanto para a base consultada (filtrada ou completa) na tela **Empresas Consultadas**.
  - **Redesign intuitivo (sem jargões técnicos) + centralização simétrica:** menu reestruturado (*Visão Geral*, *1. Analisar Planilha*, *2. Consultar na Receita*, *Empresas Consultadas*, *Ajuda* e *Configurações*), fluxo didático em 3 passos com resumo claro de quantos CNPJs já foram identificados vs. quantos vão ao portal, Configurações centralizada em 3 abas (`Pivot`) e nova tela didática `AjudaPage.xaml`.
  - **Validação:** **23/23 testes unitários** aprovados (`Release`) e build `Simnac.App` (`x64`) com **0 erros e 0 avisos**.

- [x] **[Felipe S] (2026-12-13) — Etapa D (Calibração ao Vivo do Motor WebView2 — Consulta Optantes):**
  - Direcionada a navegação do motor diretamente para `https://consopt.www8.receita.fazenda.gov.br/consultaoptantes` em `scripts/selectors.json`, `ReceitaWebViewService.cs` e `MotorWebViewPage.xaml`, eliminando o bloqueio de Same-Origin Policy do `<iframe id="frame">` de `aplicacoes.aspx?id=21` e garantindo limpeza do cookie `.AspNetCore.Mvc.CookieTempDataProvider` no domínio correto.
  - Calibrados seletores reais (`#Cnpj`, `#consultarForm button.btn-verde`) e detecção de desafio visual hCaptcha por dimensões visíveis (`getBoundingClientRect`) em `scripts/receita_simples.js`, evitando falso positivo no botão `.h-captcha` invisível.
- [x] **[Felipe S] (2026-12-13) — Etapa C.1 (Descoberta Automática, Download Resiliente e Controle de Versão do `Simples.zip`):**
  - Criados `BaseReceitaModels.cs`, `IBaseReceitaUpdaterService.cs` e `BaseReceitaUpdaterService.cs` em `Simnac.Core` com parser dinâmico de competência (`AAAA-MM/` na Receita Federal e fallback automático `AAAA-MM-DD/` no Mirror Casa dos Dados), download em streaming (80 KB) para `.part`, validação estrutural ZIP, troca atômica para `%LOCALAPPDATA%\Simnac\base_rfb\Simples.zip` e cancelamento seguro.
  - Adicionada tabela `base_rfb_versoes` em `SqliteCacheRepository.cs` para controle de versão local e bloqueio de downloads redundantes (com suporte a atualização forçada).
  - Criados 5 testes unitários com `HttpMessageHandler` mockado em `tests/Simnac.Tests/BaseReceitaUpdaterServiceTests.cs` (**21/21 testes aprovados**).
  - Adicionado card completo de gerenciamento da Base Receita Federal em `ConfiguracoesPage.xaml`/`ConfiguracoesViewModel.cs` (competência, status, `ProgressBar` em tempo real, servidor ativo, forçar atualização, cancelar e `InfoBar` de erro) e indicador/atalho na `TriagemPage.xaml`. Build `Simnac.App` (`x64`) concluído com **0 erros e 0 avisos**.
- [x] **[Felipe S] (2026-12-13) — Etapa B (Ajustes de UI WinUI 3, Ícone Oficial, URL HTTPS e Massa de Teste):**
  - Gerados `src/Simnac.App/Assets/simnac.ico` (multi-resolução) e `src/Simnac.App/Assets/simnac-icon.png` a partir de `design/interface/Logos/Icone.png`, aplicados em `<ApplicationIcon>`, `AppWindow.SetIcon` e cabeçalho do `NavigationView`.
  - Ajustado subtítulo em `MainWindow.xaml` para `"Simples Nacional"` (removido truncamento `"+ I"`).
  - Corrigido `NumberBox` em `TriagemPage.xaml` e `ConfiguracoesPage.xaml` (`SpinButtonPlacementMode="Inline"`, eliminando popup flutuante preso).
  - Corrigido layout cortado em `ConfiguracoesPage.xaml` (e `TriagemPage.xaml`) com `HorizontalScrollMode="Disabled"`, `TextWrapping="Wrap"` e `MinWidth="0"` nos `ToggleSwitch`.
  - Atualizada URL oficial da Receita para `https://www8.receita.fazenda.gov.br/simplesnacional/aplicacoes.aspx?id=21` em `scripts/selectors.json`, `ReceitaWebViewService.cs` e `MotorWebViewPage.xaml`.
  - Gerada planilha de teste `Temp/lote_teste_1000_cnpjs.xlsx` com 1.000 CNPJs válidos (incluindo 120 com zero à esquerda, em formato texto `@`).
- [x] **[Felipe S] (2026-12-13) — Etapa A (Build WinUI 3 e Testes Unitários no Windows):**
  - Ambiente Windows preparado com Git `2.56.1.2`, `.NET SDK 8.0.428` e WebView2 Runtime `160.0.4443.13`.
  - Habilitado `<EnableMsixTooling>true</EnableMsixTooling>` em `src/Simnac.App/Simnac.App.csproj` (mantendo `WindowsPackageType=None` e `WindowsAppSDKSelfContained=true`) para permitir geração de recursos `PRI` via `dotnet CLI` sem depender do Visual Studio instalado.
  - Adicionado `SqliteConnection.ClearAllPools()` no `Dispose()` de `tests/Simnac.Tests/SqliteCacheRepositoryTests.cs` e `tests/Simnac.Tests/OrquestradorTriagemServiceTests.cs` para evitar lock de arquivo `.db` no Windows.
  - Validados **16/16 testes unitários** aprovados (`Release`) e build `Simnac.App` (`x64` Unpackaged) com **0 erros e 0 avisos**, incluindo cópia de `scripts/receita_simples.js` e `scripts/selectors.json`.

- [x] **[Felipe S] (2026-12-13) — Guia de Continuidade Windows:** Criado `docs/07_GUIA_CONTINUIDADE_WINDOWS.md` com roteiro de leitura, comandos de build/execução e checklist completo de validação ao vivo no Windows Pessoal e Corporativo.
- [x] **[Felipe S] (2026-12-13) — Fase 5.2 (Renomeação Global para Simnac):**
  - Renomeados solução (`Simnac.sln`), projetos (`Simnac.Core`, `Simnac.App`, `Simnac.Tests`), diretórios, `SimnacStoragePaths.cs`, `simnac-logo.svg` e `design/interface/src/components/simnac/`.
  - Atualizados todos os namespaces, classes, arquivos XAML, `scripts/receita_simples.js` (`window.SimnacReceita`), `scripts/publish-windows-x64.ps1`, `.github/workflows/build-windows.yml` (`Simnac-win-x64-unpackaged`), protótipo (`simnac-interface`), `README.md` e toda a pasta `docs/`.
- [x] **[Felipe S] (2026-12-13) — Fase 5.1 (Integração do Protótipo de Interface e Refinamento Visual WinUI 3):** Protótipo copiado e higienizado em `design/interface/` (autoria **Felipe Lelis**) e 5 telas WinUI 3 atualizadas em `src/Simnac.App/`.
- [x] **[Felipe S] (2026-12-13) — Documentação de Stack e Estrutura:** Criados `docs/05_STACK_TECNOLOGICA.md` e `docs/06_ESTRUTURA_E_ARQUIVOS.md`.
- [x] **[Felipe S] (2026-12-13) — Fases 1 a 5:** Fundação, motor offline DuckDB + SQLite + xUnit, interface WinUI 3 Unpackaged, motor WebView2 em Modo Copiloto, exportação CSV/Excel, logger local e publicação portátil. *(Planos arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Próximos Passos

1. Subir para o GitHub para validação automática em `windows-latest` via `.github/workflows/build-windows.yml`.
2. Validar visualmente no Windows Pessoal, testar a triagem com `Temp/Simples.zip` e calibrar seletores em `scripts/selectors.json` ao vivo na Receita Federal.
3. Validar o executável portátil Unpackaged (`Simnac.App.exe`) no Windows Corporativo.
