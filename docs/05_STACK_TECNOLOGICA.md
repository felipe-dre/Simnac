# Stack Tecnológica — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-13 — [Felipe S]

> **Regra de Manutenção Contínua:** Toda nova ferramenta, biblioteca NuGet, SDK, runtime ou ação de CI/CD adicionada ao projeto **Simnac** deve ser registrada neste documento com nome, versão, descrição técnica, funcionamento e papel específico na aplicação.

---

## 1. Plataforma, Linguagem e Frameworks Base

| Tecnologia | Versão | Projeto / Escopo |
| :--- | :--- | :--- |
| **.NET SDK / Runtime** | `8.0` (`net8.0` / `net8.0-windows10.0.19041.0`) | `Simnac.Core`, `Simnac.App`, `Simnac.Tests` |
| **C#** | `12` (padrão do .NET 8 SDK) | Todo o código-fonte `.cs` |
| **Windows App SDK (WinUI 3)** | `1.6.250602001` | `Simnac.App` |
| **Microsoft.Windows.SDK.BuildTools** | `10.0.26100.1742` | `Simnac.App` (compilação XAML / WinRT) |

### Detalhamento

#### .NET 8 (`net8.0` e `net8.0-windows10.0.19041.0`)
- **O que é:** Plataforma de desenvolvimento multiplataforma e de alto desempenho da Microsoft.
- **Como funciona:** Compila o código C# em assemblies gerenciados executados pelo CLR (Common Language Runtime). O TFM `net8.0` garante portabilidade entre macOS e Windows, enquanto `net8.0-windows10.0.19041.0` habilita projeções WinRT e APIs nativas do Windows 10/11.
- **Como é utilizado no Simnac:** `Simnac.Core` e `Simnac.Tests` utilizam `net8.0` puro para rodar triagem offline, cache SQLite e testes no macOS e no Windows. `Simnac.App` utiliza `net8.0-windows10.0.19041.0` para gerar o executável desktop nativo.

#### Windows App SDK / WinUI 3 (`Microsoft.WindowsAppSDK` `1.6.250602001`)
- **O que é:** Framework nativo oficial de interface gráfica para Windows 10 e Windows 11 (Fluent Design System).
- **Como funciona:** Renderiza controles XAML nativos (`NavigationView`, `InfoBar`, `NumberBox`, `MicaBackdrop`) usando a camada visual moderna do Windows, sem depender de namespaces legados de WPF ou UWP.
- **Como é utilizado no Simnac:** Configurado em modo **Unpackaged** (`<WindowsPackageType>None</WindowsPackageType>`) e **Self-Contained** (`<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`), gerando um `.exe` portátil que roda em máquinas corporativas sem exigir certificados MSIX.

#### Microsoft.Windows.SDK.BuildTools (`10.0.26100.1742`)
- **O que é:** Pacote de ferramentas de build do Windows SDK para geração de metadados WinMD e compilação de XAML.
- **Como funciona:** Integra-se ao MSBuild durante a compilação de `Simnac.App` no Windows para compilar arquivos `.xaml` e gerar código de binding `x:Bind` fortemente tipado.
- **Como é utilizado no Simnac:** Garante que todas as Views em `src/Simnac.App/Views/` sejam compiladas em tempo de build com validação estática de bindings.

---

## 2. Arquitetura de Interface (MVVM)

| Tecnologia | Versão | Projeto / Escopo |
| :--- | :--- | :--- |
| **CommunityToolkit.Mvvm** | `8.4.0` | `Simnac.App` |

#### CommunityToolkit.Mvvm (`8.4.0`)
- **O que é:** Biblioteca oficial da Microsoft para implementação do padrão Model-View-ViewModel (MVVM) com geradores de código em tempo de compilação (Source Generators).
- **Como funciona:** A partir de atributos como `[ObservableProperty]` e `[RelayCommand]`, gera automaticamente propriedades notificáveis (`INotifyPropertyChanged`) e comandos assíncronos (`IAsyncRelayCommand`), eliminando código repetitivo.
- **Como é utilizado no Simnac:** Todas as classes em `src/Simnac.App/ViewModels/` herdam de `ObservableObject` e expõem estado e comandos diretamente para as páginas WinUI 3 via `x:Bind`.

---

## 3. Camada de Dados, Triagem Offline e Planilhas

| Tecnologia | Versão | Projeto / Escopo |
| :--- | :--- | :--- |
| **DuckDB.NET.Data.Full** | `1.5.6.1` | `Simnac.Core` |
| **Microsoft.Data.Sqlite** | `8.0.11` (+ `SQLitePCLRaw.bundle_e_sqlite3` `2.1.14`) | `Simnac.Core` |
| **ClosedXML** | `0.104.2` | `Simnac.Core` |

#### DuckDB.NET.Data.Full (`1.5.6.1`)
- **O que é:** Binding .NET completo (com binários nativos embutidos) do **DuckDB**, um banco de dados analítico colunar embarcado (in-process OLAP).
- **Como funciona:** Executa consultas SQL vetoriais diretamente sobre arquivos CSV e Parquet em streaming, sem precisar subir servidor nem carregar 50 milhões de linhas na memória RAM.
- **Como é utilizado no Simnac:** Alimenta a **Camada 1 (Triagem Offline)** em `DuckDbTriagemOfflineService.cs`. Extrai e reaproveita o arquivo interno do `Simples.zip` (`F.K03200$W.SIMPLES.CSV.*`, `ISO-8859-1`, 7 colunas sem cabeçalho, separador `;`) ou lê `.parquet`, forçando a 1ª coluna (CNPJ Básico de 8 dígitos) como `VARCHAR` para cruzar lotes de entrada em segundos e descartar Lucro Real, Lucro Presumido e MEI.

#### Microsoft.Data.Sqlite (`8.0.11`)
- **O que é:** Provedor ADO.NET leve e oficial da Microsoft para o banco relacional embarcado **SQLite**.
- **Como funciona:** Armazena dados em um único arquivo local (`.db`) transacional, operando em modo WAL (`PRAGMA journal_mode = WAL`) para leituras e gravações rápidas.
- **Como é utilizado no Simnac:** Alimenta a **Camada 2 (Cache Local e Filas)** em `SqliteCacheRepository.cs` (`%LOCALAPPDATA%\Simnac\simnac.db`). Persiste `empresas_cache` (com janela de validade configurável de 30/60/90 dias), `lotes` e `itens_fila`, mantendo todos os CNPJs como `TEXT`.

#### ClosedXML (`0.104.2`)
- **O que é:** Biblioteca .NET multiplataforma para leitura e escrita de planilhas Microsoft Excel (`.xlsx`) baseada em OpenXML, sem exigir o Excel instalado.
- **Como funciona:** Manipula pastas de trabalho, células, tipos e formatações diretamente em memória/disco no formato OpenXML.
- **Como é utilizado no Simnac:** Usada na importação de lotes `.xlsx` (`LoteImporterService.cs`, restaurando zeros à esquerda caso a planilha tenha salvo CNPJs como número) e na exportação consolidada de resultados (`ExportadorResultadosService.cs`, aplicando formato de texto `@` nas colunas de CNPJ).

---

## 4. Automação Web Nativa e Scripts Externos

| Tecnologia | Versão | Projeto / Escopo |
| :--- | :--- | :--- |
| **Microsoft.Web.WebView2** | `1.0.2903.40` | `Simnac.App` |
| **JavaScript (ES6+ Strict) + JSON** | Padrão WebView2 (Chromium/Edge) | `scripts/receita_simples.js`, `scripts/selectors.json` |

#### Microsoft.Web.WebView2 (`1.0.2903.40`)
- **O que é:** Controle de navegador embarcado baseado no motor Chromium do Microsoft Edge.
- **Como funciona:** Renderiza páginas web reais dentro de uma janela WinUI 3 e expõe a API `CoreWebView2` para navegação, execução de JavaScript (`ExecuteScriptAsync`) e gerenciamento direto de cookies (`CoreWebView2CookieManager`).
- **Como é utilizado no Simnac:** Alimenta a **Camada 3 (Motor em Modo Copiloto)** em `ReceitaWebViewService.cs` e `MotorWebViewPage.xaml`. Navega no portal da Receita Federal sem expor flags típicas de drivers externos (`navigator.webdriver`), limpa o cookie `.AspNetCore.Mvc.CookieTempDataProvider` entre consultas (evitando erro `HTTP 431`), aplica pausas aleatórias com jitter e pausa automaticamente diante de hCaptcha para resolução humana.

#### JavaScript Externo & JSON (`scripts/receita_simples.js` e `scripts/selectors.json`)
- **O que é:** Camada de scripts e mapa de seletores desacoplados do código C# compilado.
- **Como funciona:** São copiados para a pasta `scripts/` no diretório de saída do build (`CopyToOutputDirectory="PreserveNewest"`) e lidos em tempo de execução pelo `WebViewScriptLoader.cs`.
- **Como é utilizado no Simnac:** Permite ajustar seletores CSS/XPath ou marcadores textuais caso a Receita Federal altere o HTML da página de Consulta Optantes sem necessidade de recompilar o executável `.exe`.

---

## 5. Testes Automatizados

| Tecnologia | Versão | Projeto / Escopo |
| :--- | :--- | :--- |
| **xUnit** | `2.9.2` | `Simnac.Tests` |
| **xunit.runner.visualstudio** | `2.8.2` | `Simnac.Tests` |
| **Microsoft.NET.Test.Sdk** | `17.11.1` | `Simnac.Tests` |
| **coverlet.collector** | `6.0.2` | `Simnac.Tests` |

#### Suíte xUnit (`2.9.2`) + Test SDK (`17.11.1`) + Coverlet (`6.0.2`)
- **O que é:** Framework padrão de testes unitários e de integração em .NET com suporte à coleta de cobertura de código.
- **Como funciona:** Descobre e executa classes de teste anotadas com `[Fact]` e `[Theory]` via `dotnet test` (tanto no macOS quanto no Windows e no CI).
- **Como é utilizado no Simnac:** Valida todas as regras críticas de negócio em `tests/Simnac.Tests/`: normalização de CNPJ numérico/alfanumérico, importação CSV/XLSX, leitura DuckDB de `Simples.zip` em `ISO-8859-1`, validade do cache SQLite, orquestração completa das Camadas 1+2, parser de retorno da Receita e exportação CSV/XLSX.

---

## 6. CI/CD, Empacotamento e Automação de Build

| Tecnologia | Versão | Escopo |
| :--- | :--- | :--- |
| **GitHub Actions (`windows-latest`)** | `actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/upload-artifact@v4` | `.github/workflows/build-windows.yml` |
| **PowerShell (`pwsh`)** | Nativo Windows / GitHub Runner | `scripts/publish-windows-x64.ps1`, `scripts/build-installer-velopack.ps1` e CI |
| **Velopack (SDK + CLI `vpk`)** | `1.2.161` | `Simnac.App`, `scripts/build-installer-velopack.ps1`, CI |

#### Velopack (`1.2.161`)
- **O que é:** Framework moderno de empacotamento, instalação por usuário (sem exigir admin) e atualização automática para aplicativos desktop `.NET`.
- **Como funciona:** `VelopackApp.Build().Run()` em `Program.cs` gerencia os ciclos de instalação/atalhos, enquanto `UpdateManager` verifica feeds (`GithubSource` ou `SimpleFileSource` em pasta de rede) e aplica atualizações preservando o perfil do usuário. A CLI `vpk pack` gera `Simnac-win-Setup.exe`, pacotes `.nupkg` e `releases.win.json`.
- **Como é utilizado no Simnac:** Permite distribuir um único instalador `Simnac-win-Setup.exe` para o time contábil sem privilégios administrativos e atualizar o aplicativo com um clique via GitHub Releases ou pasta compartilhada da empresa.

#### GitHub Actions (`build-windows.yml`)
- **O que é:** Pipeline de integração contínua executado na nuvem em máquinas Windows (`windows-latest`).
- **Como funciona:** A cada `push` ou `pull_request` em `main`/`develop`, restaura a solução, compila `Simnac.Core`, executa `Simnac.Tests`, compila `Simnac.App` (`x64`), verifica a cópia de `scripts/` e publica o pacote portátil Unpackaged (`Simnac-win-x64-unpackaged`) como artefato.
- **Como é utilizado no Simnac:** Garante que alterações desenvolvidas no macOS sejam continuamente validadas pelo compilador WinUI 3 no Windows e gera um `.zip` pronto para uso no Windows Corporativo.

#### PowerShell (`scripts/publish-windows-x64.ps1`)
- **O que é:** Script de linha de comando para build e publicação local no Windows.
- **Como funciona:** Executa `dotnet restore`, `dotnet test` e `dotnet publish` com `-r win-x64 --self-contained true -p:WindowsPackageType=None`.
- **Como é utilizado no Simnac:** Padroniza a geração da pasta portátil contendo `Simnac.App.exe` para distribuição interna sem instalador MSIX.

---

## 7. Protótipo Interativo de Interface (`design/interface/`)

> **Nota Arquitetural:** As dependências abaixo pertencem **exclusivamente** ao protótipo visual interativo em `design/interface/` (autoria de **Felipe Lelis**), utilizado como referência viva de design para as telas nativas WinUI 3. Nenhuma dessas bibliotecas entra no executável Windows `Simnac.App.exe`.

| Tecnologia | Versão | Escopo (`design/interface/`) |
| :--- | :--- | :--- |
| **React / React DOM** | `19.2.0` | Renderização dos componentes interativos das 5 telas |
| **TypeScript** | `5.8.3` | Tipagem estática estrita dos componentes e dados simulados |
| **Vite** | `8.1.7` (`@vitejs/plugin-react` `5.2.0`) | Servidor de desenvolvimento e empacotamento do protótipo |
| **Tailwind CSS** | `4.3.5` (`@tailwindcss/vite`) | Tokens de design em `oklch` (Claro/Escuro estilo Fluent Design 2) |
| **TanStack Router / Start / Query** | `1.170.42` / `1.168.61` / `5.101.1` | Roteamento baseado em arquivos e estrutura da aplicação de referência |
| **Radix UI (`@radix-ui/react-*`)** | `1.1.x` – `2.2.x` | Primitivos acessíveis (base dos componentes em `src/components/ui/`) |
| **Lucide React** | `0.575.0` | Iconografia linear minimalista |
| **Recharts** | `2.15.4` | Biblioteca auxiliar de gráficos |
| **Vitest + Testing Library** | `4.1.12` / `16.0.0` | Validação automatizada de rotas do protótipo |
| **ESLint + Prettier** | `9.32.0` / `3.7.3` | Padronização e formatação do código TypeScript/TSX |
