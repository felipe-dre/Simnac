# Simnac

Aplicativo desktop nativo para Windows (**WinUI 3 + WebView2**) desenvolvido em **.NET 8** para automatizar a consulta em lote do enquadramento no **Simples Nacional** e a verificação de opção pelo **Regime Regular de IBS/CBS** (Reforma Tributária), sem dependência de APIs pagas.

---

## Arquitetura em 3 Camadas

1. **Camada 1 — Triagem Offline (`DuckDB.NET` + `Simples.zip`/Parquet):**
   Cruza lotes de entrada (3.000 a 5.000+ CNPJs) contra a base pública mensal da Receita Federal em segundos, descartando empresas claramente fora do Simples Nacional ou enquadradas como MEI antes de qualquer acesso online.
2. **Camada 2 — Cache Local (`SQLite`):**
   Armazena o histórico de verificações com janela de validade configurável (30, 60 ou 90 dias), evitando reconsultas desnecessárias.
3. **Camada 3 — Motor Nativo em Modo Copiloto (`WinUI 3` Unpackaged + `WebView2`):**
   Navega no portal oficial da Receita Federal usando o componente nativo WebView2, limpa o cookie `.AspNetCore.Mvc.CookieTempDataProvider` entre consultas (evitando erro HTTP 431), aplica pausas aleatórias e pausa automaticamente quando há hCaptcha para validação manual do operador.

---

## Estrutura do Repositório

```text
Simnac/
├── .github/workflows/build-windows.yml   # CI Windows para validação do WinUI 3 e testes
├── design/interface/                     # Protótipo visual interativo (Fluent Design 2)
├── docs/                                 # Regras, arquitetura, planejamento, status, stack e arquivos
├── scripts/                              # Scripts externos carregados em runtime pelo WebView2
├── src/
│   ├── Simnac.Core/                      # Biblioteca .NET 8 multiplataforma (macOS e Windows)
│   └── Simnac.App/                       # Aplicativo WinUI 3 Unpackaged (.exe nativo Windows)
└── tests/
    └── Simnac.Tests/                     # Testes unitários xUnit para Simnac.Core
```

---

## Como Compilar e Testar

### No macOS (núcleo e testes unitários)
O compilador XAML do WinUI 3 é exclusivo do Windows, mas todo o domínio (`Simnac.Core`) e os testes (`Simnac.Tests`) compilam e executam nativamente no macOS:

```bash
dotnet build src/Simnac.Core/Simnac.Core.csproj
dotnet test tests/Simnac.Tests/Simnac.Tests.csproj
```

### No Windows (solução completa com WinUI 3)
Requer **.NET 8 SDK** e **Microsoft Edge WebView2 Runtime** (nativo no Windows 11):

```powershell
dotnet restore Simnac.sln
dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release
dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64
```

### Empacotamento Unpackaged (Windows Corporativo)
O projeto `Simnac.App` está configurado com `<WindowsPackageType>None</WindowsPackageType>` e `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`, permitindo gerar uma pasta portátil com `.exe` padrão sem exigir certificados MSIX:

```powershell
dotnet publish src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o ./publish/win-x64
```

---

## Governança e Documentação

Consulte a pasta `docs/` para as diretrizes completas de engenharia:
- `docs/00_REGRAS_E_PADROES.md` — padrões de código, WinUI 3, MVVM e autoria.
- `docs/01_ARQUITETURA.md` — fluxo das 3 camadas, banco local e motor WebView2.
- `docs/02_PLANEJAMENTO.md` — roadmap e plano ativo.
- `docs/03_STATUS_ATUAL.md` — painel de acompanhamento de entregas.
- `docs/04_DECISOES_TECNICAS.md` — registro de decisões arquiteturais (ADRs).
- `docs/05_STACK_TECNOLOGICA.md` — inventário completo de tecnologias, versões e uso.
- `docs/06_ESTRUTURA_E_ARQUIVOS.md` — catálogo detalhado de todas as pastas e arquivos.
- `docs/07_GUIA_CONTINUIDADE_WINDOWS.md` — roteiro prático para retomada, validação ao vivo e empacotamento no Windows.
