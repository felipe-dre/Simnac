# Estrutura de Pastas e Arquivos — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-13 — [Felipe S]

Este documento cataloga todas as pastas e arquivos versionados do repositório **Simnac**, descrevendo o conteúdo de cada diretório, a finalidade de cada arquivo e como ele é utilizado na operação do sistema.

---

## 1. Raiz do Repositório (`/`)

A raiz contém a solução `.NET`, a documentação principal de entrada e as configurações globais de Git. *(Nota: a pasta local `Temp/` usada para armazenar `Simples.zip` e insumos de teste é ignorada pelo `.gitignore` e não é versionada).*

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `Simnac.sln` | Definição da solução Visual Studio / .NET unificando `Simnac.Core`, `Simnac.App` e `Simnac.Tests` com mapeamentos `Debug`/`Release` (`x86`, `x64`, `ARM64`). | Ponto central para restaurar, compilar e abrir o projeto completo no Visual Studio, Rider ou `dotnet` CLI. |
| `README.md` | Visão geral do projeto, arquitetura em 3 camadas, árvore resumida e comandos de build/teste/publicação. | Porta de entrada técnica para quem clona ou baixa o repositório no macOS, Windows Pessoal ou Windows Corporativo. |
| `.gitignore` | Regras de exclusão (`bin/`, `obj/`, `*.db`, `*.sqlite`, `Temp/`, `Simples.zip`, `.DS_Store`, etc.). | Impede que binários compilados, bancos locais e bases pesadas da Receita Federal sejam enviados ao Git. |
| `nuget.config` | Declaração explícita da fonte pública `nuget.org` (`v3/index.json`) para a solução. | Garante `dotnet restore` automático em máquinas com `.NET SDK` instalado no perfil do usuário (sem Visual Studio). |

---

## 2. `.github/workflows/`

Contém as definições de automação de CI/CD no GitHub.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `.github/workflows/build-windows.yml` | Pipeline YAML para runner `windows-latest` com etapas de restore, build do `Simnac.Core`, execução do `Simnac.Tests`, build WinUI 3 `x64`, validação da pasta `scripts/` e upload do artefato portátil `Simnac-win-x64-unpackaged`. | Valida automaticamente no Windows qualquer código enviado a partir do macOS e disponibiliza o executável portátil pronto para download. |

---

## 3. `docs/` e `docs/historico/`

### `docs/`
Concentra toda a governança, arquitetura, planejamento ativo, decisões técnicas, stack e catálogo de arquivos do projeto.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `docs/00_REGRAS_E_PADROES.md` | Diretrizes de autoria (`[Felipe S]` / `[Felipe Santos]`), governança de `.md`, padrões .NET 8, WinUI 3 estrito, MVVM e fluxo entre os 3 computadores. | Guia normativo consultado antes e durante qualquer alteração no repositório. |
| `docs/01_ARQUITETURA.md` | Desenho técnico da arquitetura híbrida em 3 camadas, layout real do `Simples.zip`, schema lógico e estrutura dos projetos. | Referência arquitetural de fluxo de dados entre DuckDB, SQLite e WebView2. |
| `docs/02_PLANEJAMENTO.md` | Roadmap macro e plano ativo do ciclo atual (mantido abaixo de 200 linhas). | Garante que toda funcionalidade seja planejada antes da implementação. |
| `docs/03_STATUS_ATUAL.md` | Painel vivo com fase atual, tarefas em andamento, entregas recentes e próximos passos (abaixo de 200 linhas). | Acompanhamento rápido do estado do projeto entre colaboradores. |
| `docs/04_DECISOES_TECNICAS.md` | ADRs (`ADR-001` a `ADR-005`) justificando arquitetura em 3 camadas, Unpackaged, desacoplamento macOS/Windows, CNPJ como texto e scripts externos. | Preserva o histórico do *porquê* das principais escolhas de engenharia. |
| `docs/05_STACK_TECNOLOGICA.md` | Inventário completo de SDKs, pacotes NuGet, scripts, testes e CI/CD com versões, funcionamento e uso no app. | Referência viva de dependências; atualizado sempre que uma nova ferramenta ou pacote for adicionado. |
| `docs/06_ESTRUTURA_E_ARQUIVOS.md` | Catálogo detalhado de todas as pastas e arquivos do projeto (este documento). | Mapa de navegação rápida para manutenção e onboarding nos 3 ambientes. |
| `docs/07_GUIA_CONTINUIDADE_WINDOWS.md` | Roteiro passo a passo de retomada, build, validação visual, calibração do WebView2, instalador Velopack e recomendações para TI Corporativo. | Guia inicial para continuidade e implantação no Windows Pessoal e Corporativo. |
| `docs/08_SINCRONIZACAO_SHAREPOINT.md` | Arquitetura da Pasta Compartilhada da Equipe (`BaseSimnac`), lógica *Append-Only* + consolidação frequente sem conflitos no OneDrive e passo a passo no Windows Corporativo. | Referência técnica e operacional para implantar o compartilhamento de base no SharePoint. |

### `docs/historico/`
Arquivo morto para rotação de histórico, mantendo os arquivos principais em `docs/` leves e abaixo de 200 linhas.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `docs/historico/CHANGELOG_ARQUIVO.md` | Registros antigos rotacionados de `docs/03_STATUS_ATUAL.md`. | Preserva histórico antigo sem poluir o painel ativo. |
| `docs/historico/PLANOS_CONCLUIDOS.md` | Planos detalhados das Fases 1 a 5 já finalizadas, movidos de `docs/02_PLANEJAMENTO.md`. | Mantém rastreabilidade dos planos executados em cada fase. |

---

## 4. `scripts/`

Armazena scripts externos do motor WebView2 (desacoplados do binário C#) e utilitários de publicação Windows.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `scripts/selectors.json` | URL do portal da Receita, nome do cookie `.AspNetCore.Mvc.CookieTempDataProvider`, seletores CSS de iframe/campo CNPJ/botão/hCaptcha/resultado e marcadores de texto. | Lido em runtime pelo `WebViewScriptLoader.cs` e passado ao JS no WebView2; permite ajustar seletores em campo sem recompilar o `.exe`. |
| `scripts/receita_simples.js` | Módulo `window.SimnacReceita` com `detectCaptcha`, `fillCnpj` (como string), `submitConsulta`, `hasResultLoaded` e `extractResult`. | Injetado em runtime na página da Receita pelo `ReceitaWebViewService.cs` para automatizar preenchimento e extração DOM. |
| `scripts/publish-windows-x64.ps1` | Script PowerShell que executa `dotnet restore`, `dotnet test` e `dotnet publish` (`win-x64`, Unpackaged, Self-Contained). | Gera a pasta portátil com `Simnac.App.exe` pronta para rodar no Windows Corporativo sem MSIX. |
| `scripts/build-installer-velopack.ps1` | Script PowerShell que publica `Simnac.App` (`win-x64`) e executa `vpk pack` (com suporte opcional a `-SignParams`). | Gera `publish\releases\Simnac-win-Setup.exe` e os arquivos de feed para atualização automática via Velopack. |
| `scripts/criar-estrutura-sharepoint.ps1` | Script PowerShell que cria `BaseSimnac\` com todas as subpastas (`base_mensal`, `consultas`, `consolidado`, `atualizacoes`) e `LEIA-ME.txt`. | Gera no Windows Corporativo a estrutura pronta para arrastar diretamente para o SharePoint. |

---

## 5. `src/Simnac.Core/` (Biblioteca Multiplataforma `net8.0`)

Núcleo de negócio, acesso a dados e serviços independentes de UI. Compila e executa integralmente no macOS e no Windows.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `src/Simnac.Core/Simnac.Core.csproj` | Definição do projeto `net8.0` com referências NuGet `ClosedXML`, `DuckDB.NET.Data.Full` e `Microsoft.Data.Sqlite`. | Compila a biblioteca `Simnac.Core.dll` consumida por `Simnac.App` e `Simnac.Tests`. |

### `src/Simnac.Core/Models/`
Contém entidades de domínio, enums e regras de normalização de CNPJ.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `CnpjNormalizer.cs` | Métodos estáticos `Normalizar`, `ExtrairCnpjBasico` e `PossuiFormatoValido`. | Limpa pontuação mantendo CNPJ sempre como `string` (14 e 8 chars), preservando zeros à esquerda e suportando formato alfanumérico. |
| `StatusEnquadramento.cs` | Enums `StatusSimplesNacional`, `StatusRegimeIbsCbs`, `OrigemResultado` e `StatusItemFila`. | Padroniza todos os estados tributários e de fila entre DuckDB, SQLite, parser e UI. |
| `EmpresaEntrada.cs` | Records `EmpresaEntrada`, `LinhaInvalidaImportacao` e `ResultadoImportacaoLote`. | Representa os registros validados, duplicados removidos e erros de um arquivo importado. |
| `RegistroSimplesOffline.cs` | Record `RegistroSimplesOffline` e método `ClassificarStatus()`. | Modela uma linha da base pública `Simples.zip` e decide se a empresa é `OptanteSimples`, `NaoOptante` ou `Mei`. |
| `RegistroCacheEmpresa.cs` | Records `RegistroCacheEmpresa` (com `EstaValido`), `LoteProcessamento`, `ItemFilaConsulta`, `ResumoTriagemLote` e `ResultadoConsultaPortal`. | Estrutura os dados persistidos no SQLite, itens da fila web e resumos exibidos na UI. |
| `BaseReceitaModels.cs` | Enum `FonteBaseReceita` e records `BaseReceitaDisponivel`, `RegistroBaseReceitaLocal`, `BaseDownloadProgress`, `ResultadoVerificacaoBase` e `ResultadoAtualizacaoBase`. | Modela a descoberta, progresso de streaming e controle de versão da base `Simples.zip`. |
| `DetalhesConsultaPortal.cs` | Record `DetalhesConsultaPortal` com serialização JSON compacta para `detalhes_json`. | Armazena textos completos de Simples, SIMEI, IBS, CBS, Períodos Anteriores, Eventos Futuros e MEI TAC (`+ Mais informações`). |
| `ExportacaoColunasConfig.cs` | Classe `ExportacaoColunasConfig` com presets `CriarPadraoEssencial` e `CriarCompleto`. | Controla quais colunas o usuário deseja incluir nas planilhas Excel e CSV exportadas. |
| `TeamSyncModels.cs` | Records `ResultadoSincronizacaoEquipe` e `ResultadoPublicacaoEquipe`. | Modela os resultados de importação, publicação e consolidação na pasta compartilhada da equipe. |

### `src/Simnac.Core/Interfaces/`
Contém os contratos que desacoplam o núcleo da camada de interface WinUI 3.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `ILoteImporter.cs` | Interface `ILoteImporter` (`ImportarAsync`). | Contrato para leitores de arquivos de lote (CSV, TXT, XLSX). |
| `ITriagemOfflineService.cs` | Interface `ITriagemOfflineService` (`ValidarBaseAsync`, `ConsultarLoteOfflineAsync`). | Contrato da Camada 1 (triagem offline em DuckDB). |
| `ICacheRepository.cs` | Interface `ICacheRepository` (operações de schema, cache, lotes e fila). | Contrato da Camada 2 (persistência em SQLite). |
| `IOrquestradorTriagemService.cs` | Interfaces `IOrquestradorTriagemService`, `IResultadoReceitaParser` e `IExportadorResultadosService`. | Contratos do pipeline de triagem, interpretação de texto do portal e exportação CSV/Excel. |
| `IBaseReceitaUpdaterService.cs` | Interface `IBaseReceitaUpdaterService` (`ObterBaseLocalAsync`, `DescobrirUltimaVersaoDisponivelAsync`, `VerificarStatusAsync`, `VerificarEBaixarAsync`). | Contrato do serviço de atualização automática e controle de versão da base `Simples.zip`. |
| `ITeamSyncService.cs` | Interface `ITeamSyncService` (`InicializarEstruturaCompartilhada`, `PublicarConsultasAsync`, `SincronizarEConsolidarAsync`). | Contrato da sincronização compartilhada via SharePoint / OneDrive. |

### `src/Simnac.Core/Data/`
Contém as implementações concretas de acesso a dados locais (DuckDB e SQLite).

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `SimnacStoragePaths.cs` | Métodos para resolver `%LOCALAPPDATA%\Simnac\` e o caminho do `simnac.db`. | Garante gravação em diretório com permissão de escrita no perfil do usuário (crucial no Windows Corporativo). |
| `DuckDbTriagemOfflineService.cs` | Implementação de `ITriagemOfflineService` com cache de extração do `Simples.zip`, `read_csv` (`latin-1`, 7 colunas `VARCHAR`) e `read_parquet`. | Executa a Camada 1 cruzando lotes contra os +50M de registros da Receita em segundos. |
| `SqliteCacheRepository.cs` | Implementação de `ICacheRepository` em WAL mode com tabelas `empresas_cache`, `lotes` e `itens_fila`. | Executa a Camada 2 armazenando histórico, validade do cache e estado da fila de consultas. |

### `src/Simnac.Core/Services/`
Contém os serviços de negócio, importação, parsing, exportação e logging.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `ConsultaQueueSettings.cs` | Classe de configuração `ConsultaQueueSettings` (dias de cache, pausa min/max, consultar não encontrados). | Parametriza o comportamento do orquestrador e do motor WebView2. |
| `LoteImporterService.cs` | Implementação de `ILoteImporter` para `.csv`, `.txt` e `.xlsx` (`ClosedXML`). | Detecta cabeçalhos/delimitadores, restaura zeros à esquerda de células numéricas no Excel e deduplica CNPJs. |
| `OrquestradorTriagemService.cs` | Implementação de `IOrquestradorTriagemService`. | Executa o pipeline completo: Importação → DuckDB → Cache SQLite → geração da fila residual para o WebView2. |
| `ResultadoReceitaParser.cs` | Implementação de `IResultadoReceitaParser` com regex e normalização de acentos. | Interpreta o texto extraído do portal da Receita classificando Simples Nacional, SIMEI e Regime Regular de IBS/CBS. |
| `ExportadorResultadosService.cs` | Implementação de `IExportadorResultadosService`. | Exporta os resultados do lote para CSV (UTF-8 com BOM, `;`) e Excel `.xlsx` (CNPJ em formato texto `@`). |
| `FileLoggerService.cs` | Gravador thread-safe de logs diários (`simnac-AAAA-MM-DD.log`). | Registra eventos operacionais e exceções em `%LOCALAPPDATA%\Simnac\logs\` para diagnóstico. |
| `BaseReceitaUpdaterService.cs` | Implementação de `IBaseReceitaUpdaterService` com parsers HTML (RFB `AAAA-MM/` e Mirror Casa dos Dados `AAAA-MM-DD/`), streaming 80 KB para `.part`, validação ZIP e controle SQLite. | Automatiza a atualização mensal resiliente da base pública `Simples.zip` sem carregar o arquivo em RAM. |
| `TeamSyncService.cs` | Implementação de `ITeamSyncService` com arquivos JSONL imutáveis em `consultas\`, consolidação frequente em `consolidado\` e detecção de `base_mensal\` / `atualizacoes\`. | Permite que toda a equipe compartilhe CNPJs consultados via SharePoint/OneDrive sem conflitos. |

---

## 6. `src/Simnac.App/` (Aplicativo WinUI 3 Unpackaged)

Camada de apresentação nativa para Windows 10/11 usando `Microsoft.UI.Xaml`, padrão MVVM (`CommunityToolkit.Mvvm`) e `WebView2`.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `src/Simnac.App/Simnac.App.csproj` | Configuração `WinExe` (`net8.0-windows10.0.19041.0`), `UseWinUI`, `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`, pacotes NuGet e cópia automática de `scripts/`. | Define o build portátil Unpackaged do aplicativo Windows. |
| `src/Simnac.App/app.manifest` | Manifesto de compatibilidade Windows 10/11 e DPI awareness `PerMonitorV2`. | Garante renderização nítida em monitores de alta densidade (HiDPI). |
| `src/Simnac.App/App.xaml` e `App.xaml.cs` | Recursos globais `XamlControlsResources` e inicialização da `MainWindow`. | Ponto de entrada da aplicação WinUI 3. |
| `src/Simnac.App/Program.cs` | Ponto de entrada explícito (`DISABLE_XAML_GENERATED_MAIN`) executando `VelopackApp.Build().Run()` antes do WinUI 3. | Habilita hooks de instalação, criação de atalhos e reinício automático após atualizações Velopack. |
| `src/Simnac.App/MainWindow.xaml` e `MainWindow.xaml.cs` | Janela principal com `MicaBackdrop`, `NavigationView` (5 seções) e gerenciamento de tema Claro/Escuro. | Shell de navegação do aplicativo desktop. |
| `src/Simnac.App/Assets/` | Contém `simnac.ico` (ícone multi-resolução do `.exe`/janela), `simnac-icon.png` (ícone do cabeçalho), `simnac-logo.svg` e `.gitkeep`. | Centraliza ícones e recursos visuais da aplicação WinUI 3. |

### `src/Simnac.App/Services/`
Serviços de infraestrutura exclusivos da camada desktop Windows.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `AppServices.cs` | Composition root estático expondo instâncias compartilhadas dos serviços do Core e da App. | Fornece acesso centralizado aos serviços para os ViewModels e Pages. |
| `AppSettingsService.cs` | Classes `AppUserSettings` e `AppSettingsService` com serialização JSON. | Persiste preferências do usuário em `%LOCALAPPDATA%\Simnac\settings.json`. |
| `FilePickerService.cs` | Wrapper para `FileOpenPicker` e `FileSavePicker` usando `InitializeWithWindow`. | Abre diálogos nativos de arquivo do Windows funcionando corretamente em modo Unpackaged. |
| `WebViewScriptLoader.cs` | Constante do cookie HTTP 431 e leitura assíncrona de `scripts/receita_simples.js` e `scripts/selectors.json`. | Carrega em runtime os scripts desacoplados para o WebView2. |
| `ReceitaWebViewService.cs` | Orquestrador da Camada 3 sobre `WebView2`: limpeza do cookie `.AspNetCore.Mvc.CookieTempDataProvider`, jitter, expansão de `+ Mais informações`, cálculo de ETA, detecção/pausa/retomada de hCaptcha (`MessageBeep` + Toast) e gravação no SQLite. | Executa a fila residual de CNPJs no portal oficial da Receita Federal em Modo Copiloto. |
| `WindowsNotificationService.cs` | Serviço de notificações nativas Toast (`AppNotificationManager`, compatível com Unpackaged) e destaque na barra de tarefas (`FlashWindowEx`). | Notifica o operador quando a fila termina ou quando a Receita solicita verificação humana (captcha). |
| `AppUpdateService.cs` | Wrapper sobre `Velopack.UpdateManager` suportando `GithubSource`, HTTP e pasta de rede corporativa (`SimpleFileSource`). | Verifica, baixa e aplica atualizações automáticas do Simnac preservando os dados do usuário. |

### `src/Simnac.App/ViewModels/`
ViewModels baseados em `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`).

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `MainViewModel.cs` | Estado global e título da seção ativa da janela principal. | Suporte ao shell `MainWindow`. |
| `DashboardViewModel.cs` | Carregamento de total do cache, lotes recentes e pendências (`LoteResumoItem`). | Alimenta os cartões e a lista da `DashboardPage`. |
| `TriagemViewModel.cs` | Seleção de arquivo de lote e `Simples.zip`, parâmetros de validade e execução assíncrona do `OrquestradorTriagemService`. | Controla o fluxo da `TriagemPage`. |
| `MotorWebViewViewModel.cs` | Seleção de lote (`LoteOptionItem`), barra de progresso, estado `AguardandoCaptcha` e comandos `ExportarCsvCommand` / `ExportarExcelCommand`. | Controla a interface da `MotorWebViewPage`. |
| `CacheViewModel.cs` | Filtro de busca e coleção `CacheDisplayItem` consultando `ICacheRepository`. | Controla a listagem da `CachePage`. |
| `ConfiguracoesViewModel.cs` | Edição e salvamento de base padrão, validade de cache, pausas (jitter), tema e exibição de caminhos locais. | Controla a `ConfiguracoesPage`. |

### `src/Simnac.App/Views/`
Páginas XAML (`Microsoft.UI.Xaml.Controls.Page`) e code-behind mínimo.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `DashboardPage.xaml` / `.cs` | Cartões de métricas do cache/lotes e lista de lotes recentes. | Tela inicial de visão executiva. |
| `TriagemPage.xaml` / `.cs` | Formulário de seleção de lote e base RFB, `NumberBox`, `ToggleSwitch`, `ProgressRing` e resumo de redução. | Tela de execução da triagem offline (Camadas 1 e 2). |
| `MotorWebViewPage.xaml` / `.cs` | Barra de controle de fila, `ProgressBar`, `InfoBar` de Modo Copiloto, botões de exportação e componente `<WebView2 />`. | Tela operacional de consulta ao vivo na Receita Federal (Camada 3). |
| `CachePage.xaml` / `.cs` | Barra de pesquisa e lista de empresas armazenadas no SQLite. | Tela de consulta e auditoria da base local. |
| `ConfiguracoesPage.xaml` / `.cs` | Configurações centralizadas em 3 abas (`Pivot`): Geral e Base Mensal, Personalizar Planilha (colunas do relatório) e Avançado. | Tela de gestão da base `Simples.zip`, personalização de exportação e preferências técnicas. |
| `AjudaPage.xaml` / `.cs` | Guia didático passo a passo voltado para usuários de contabilidade (sem jargões de TI). | Explica o fluxo em 4 passos, a lógica do `Simples.zip`, IBS/CBS, verificação de segurança e personalização de planilhas. |

---

## 7. `tests/Simnac.Tests/` (Suíte de Testes xUnit `net8.0`)

Projeto multiplataforma que valida o `Simnac.Core` no macOS, Windows e GitHub Actions.

| Arquivo | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `Simnac.Tests.csproj` | Configuração `net8.0` com xUnit, Test SDK, Coverlet e referência a `Simnac.Core`. | Executa testes automatizados via `dotnet test`. |
| `CnpjNormalizerTests.cs` | Testes de limpeza, preservação de zeros à esquerda e formato alfanumérico. | Garante integridade da chave primária CNPJ em todo o sistema. |
| `LoteImporterServiceTests.cs` | Testes de importação CSV com deduplicação/inválidos e Excel com célula numérica perdendo zeros. | Valida entrada limpa de planilhas reais de clientes. |
| `DuckDbTriagemOfflineServiceTests.cs` | Teste end-to-end gerando um `.zip` `ISO-8859-1` no layout `F.K03200$W.SIMPLES.CSV.*` e consultando via DuckDB. | Valida a Camada 1 com fidelidade ao arquivo real da Receita Federal. |
| `SqliteCacheRepositoryTests.cs` | Testes de persistência, recuperação e expiração por janela de dias (30 vs 60 dias). | Valida as regras de validade da Camada 2. |
| `OrquestradorTriagemServiceTests.cs` | Teste integrado combinando importação CSV + `Simples.zip` + cache SQLite pré-populado. | Garante que apenas optantes fora do cache (e recém-abertos configurados) vão para a fila web. |
| `ResultadoReceitaParserTests.cs` | Testes de interpretação de textos de Optante com Regime Regular IBS/CBS, Não Optante e SIMEI. | Valida a classificação tributária extraída do portal. |
| `ExportadorResultadosServiceTests.cs` | Testes de geração de CSV e `.xlsx` verificando preservação de zeros à esquerda. | Garante saída confiável para abertura no Excel corporativo. |
| `BaseReceitaUpdaterServiceTests.cs` | Testes com `HttpMessageHandler` mockado para parser HTML RFB/Mirror, fallback automático, bloqueio de download redundante, atualização forçada e cancelamento seguro do `.part`. | Valida toda a resiliência do atualizador automático do `Simples.zip` no macOS e no Windows. |
| `TeamSyncServiceTests.cs` | Testes da estrutura `BaseSimnac`, publicação imutável, regra *Last-Write-Wins* (preservando `+ Mais informações`) e consolidação automática de deltas. | Garante sincronização livre de conflitos no SharePoint/OneDrive. |

---

## 8. `design/interface/` (Protótipo Interativo de Interface — Autoria: Felipe Lelis)

Contém o protótipo interativo completo em React + TypeScript + Tailwind v4 que serve como especificação visual viva (Fluent Design 2 / Windows 11) para o aplicativo WinUI 3 `src/Simnac.App/`. Mantido isolado fora de `src/` para preservar `Simnac.sln` 100% `.NET`.

| Arquivo / Pasta | O que contém | Para que serve e como é utilizado |
| :--- | :--- | :--- |
| `design/interface/package.json` | Metadados (`simnac-interface`, autor `Felipe Lelis`), scripts (`dev`, `build`, `test`, `lint`) e dependências front-end. | Gerencia a execução local do protótipo via `npm` ou `bun`. |
| `design/interface/vite.config.ts` | Configuração padrão do Vite com `vite-tsconfig-paths`, `@tailwindcss/vite`, `@tanstack/react-start/plugin/vite` e `@vitejs/plugin-react`. | Compila e serve o protótipo em modo desenvolvimento/preview. |
| `design/interface/vitest.config.ts`, `tsconfig.json`, `eslint.config.js`, `.prettierrc`, `components.json`, `bunfig.toml` | Configurações de testes Vitest/jsdom, compilador TypeScript, lint/formatação e registro de componentes UI. | Padronizam qualidade de código e build do protótipo. |
| `design/interface/README.md` | Documentação de autoria (`Felipe Lelis`), resumo das 5 telas e comandos de execução. | Guia rápido para abrir e evoluir o protótipo de design. |
| `design/interface/public/favicon.svg` e `robots.txt` | Ícone vetorial oficial do Simnac (`#0067C0` com traço `S` branco) e política padrão de robôs. | Identidade visual do protótipo (também espelhada em `src/Simnac.App/Assets/simnac-logo.svg`). |
| `design/interface/src/styles.css` | Tokens semânticos em `oklch` (temas Claro e Escuro inspirados em Mica/Fluent Design 2) e tipografia (`Segoe UI Variable` / `JetBrains Mono`). | Define toda a paleta visual e a aparência desktop Windows 11 do protótipo. |
| `design/interface/src/routes/__root.tsx` e `index.tsx` | Layout raiz (`author: Felipe Lelis`), barra de título Windows 11 simulada, `NavigationView` lateral recolhível, alternância de tema e roteamento das 5 telas. | Orquestra a navegação interativa do protótipo. |
| `design/interface/src/components/simnac/ui.tsx` | Primitivos estilizados (`Card`, `Btn`, `Badge`, `Toggle`, `PageHeader`, `Segmented`). | Garante consistência visual entre as 5 telas do protótipo. |
| `design/interface/src/components/simnac/Dashboard.tsx` | 4 KPIs, funil visual das 3 camadas, gráfico donut de distribuição tributária e tabela de lotes recentes. | Referência visual direta de `src/Simnac.App/Views/DashboardPage.xaml`. |
| `design/interface/src/components/simnac/Triagem.tsx` | Seleção de lote e `Simples.zip`, presets 30/60/90d, simulação animada em 3 etapas e 6 cards de resumo. | Referência visual direta de `src/Simnac.App/Views/TriagemPage.xaml`. |
| `design/interface/src/components/simnac/Motor.tsx` | Barra de comando com pills HTTP 431/jitter, toggle demonstrativo de hCaptcha, `InfoBar` Modo Copiloto e split 70/30 (portal Receita + Fila ao Vivo). | Referência visual direta de `src/Simnac.App/Views/MotorWebViewPage.xaml`. |
| `design/interface/src/components/simnac/Cache.tsx` | Busca por CNPJ/Razão Social, chips de filtro rápido e tabela corporativa com preservação de zeros e CNPJ alfanumérico. | Referência visual direta de `src/Simnac.App/Views/CachePage.xaml`. |
| `design/interface/src/components/simnac/Config.tsx` | Cartões agrupados no estilo Windows 11 Settings, seletor de tema e cópia rápida de caminhos locais. | Referência visual direta de `src/Simnac.App/Views/ConfiguracoesPage.xaml`. |
| `design/interface/src/components/ui/` | Biblioteca de componentes base Radix UI / shadcn/ui (botões, diálogos, tabelas, switches, etc.). | Suporte reutilizável para futuras evoluções de telas no protótipo. |
| `design/interface/src/lib/`, `src/hooks/`, `src/router.tsx`, `src/server.ts`, `src/start.ts`, `src/routeTree.gen.ts` | Utilitário `cn`, captura de erros SSR/HTML, hook de viewport e bootstrap do TanStack Router/Start. | Infraestrutura técnica de execução do protótipo. |
| `design/interface/src/test/` | `setup.ts` e `app-routing.test.tsx` (Vitest). | Verifica integridade do roteamento principal (`/`) do protótipo. |
