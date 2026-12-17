# Regras e Padrões do Projeto Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-17 — [Felipe S]

---

## 1. Autoria e Rastreabilidade

- Toda entrega, plano técnico, registro de status, decisão arquitetural (ADR) ou entrada de changelog deve incluir a identificação do autor e a data no formato `AAAA-MM-DD`:
  - `[Felipe S]` — alterações e registros realizados na frente principal de engenharia.
  - `[Felipe Santos]` — alterações e registros realizados na frente paralela de colaboração.
- Mensagens de commit, comentários de código, documentação e interface do usuário devem manter linguagem técnica clara, direta e profissional em português (ou inglês técnico padronizado para identificadores de código).

---

## 2. Governança de Documentação

1. **Planejar antes de codificar:** Toda funcionalidade, correção estrutural ou refatoração precisa ter seu plano registrado em `docs/02_PLANEJAMENTO.md` antes da criação ou alteração de código, listando escopo, arquivos impactados e critérios de aceite.
2. **Atualização imediata de status:** Ao concluir qualquer tarefa, atualizar `docs/03_STATUS_ATUAL.md` com data e tag do autor. Se houver mudança estrutural, de arquivos ou de dependências, atualizar também `docs/01_ARQUITETURA.md`, `docs/04_DECISOES_TECNICAS.md`, `docs/05_STACK_TECNOLOGICA.md` e `docs/06_ESTRUTURA_E_ARQUIVOS.md`.
3. **Rotação de histórico (limite de 200 linhas):**
   - `docs/02_PLANEJAMENTO.md` e `docs/03_STATUS_ATUAL.md` devem permanecer enxutos, contendo apenas o trabalho ativo, os últimos itens concluídos e os próximos passos.
   - Sempre que qualquer um desses arquivos ultrapassar **200 linhas**, ou ao final de cada fase concluída, os registros anteriores devem ser movidos para `docs/historico/PLANOS_CONCLUIDOS.md` e `docs/historico/CHANGELOG_ARQUIVO.md`.

---

## 3. Padrões de Código (.NET 10, WinUI 3 e MVVM)

### 3.1. Separação Multiplataforma
- **`Simnac.Core`** (`net10.0`) e **`Simnac.Tests`** (`net10.0`) devem ser 100% independentes de APIs do Windows, compilando e executando testes tanto no macOS quanto no Windows.
- **`Simnac.App`** (`net10.0-windows10.0.19041.0`) concentra exclusivamente a camada de interface WinUI 3 e integrações nativas do Windows (como `WebView2`).
- As convenções de estilo, formatação, `IHttpClientFactory` e nomenclatura seguem o `.editorconfig` na raiz do repositório.

### 3.2. WinUI 3 Estrito
- Utilizar exclusivamente namespaces `Microsoft.UI.Xaml.*` e `Microsoft.UI.*`.
- **Proibido** referenciar namespaces legados de WPF (`System.Windows.*`) ou UWP (`Windows.UI.Xaml.*`).
- O aplicativo deve operar em modo **Unpackaged** (`<WindowsPackageType>None</WindowsPackageType>`) com `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`, permitindo execução direta via `.exe` em máquinas corporativas sem exigir assinatura MSIX.
- Adotar o padrão visual do Windows 11: backdrop Mica, `NavigationView`, cantos arredondados e suporte completo aos temas Claro e Escuro.

### 3.3. Arquitetura MVVM
- Usar `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`).
- Views (`.xaml` e `.xaml.cs`) não devem conter regras de negócio; o code-behind fica restrito à inicialização da página, ciclo de vida visual e ponte mínima com o controle `WebView2`.
- Dependências entre UI e núcleo devem sempre atravessar contratos definidos em `Simnac.Core/Interfaces`.

### 3.4. Dados Tributários e Segurança Operacional
- **CNPJ sempre como `string`:** Tanto o CNPJ completo (14 caracteres) quanto o CNPJ Básico (8 caracteres) devem ser armazenados e processados exclusivamente como texto (`TEXT`/`string`), preservando zeros à esquerda e garantindo compatibilidade com o CNPJ alfanumérico da Receita Federal.
- **Scripts WebView2 externos:** Seletores CSS/XPath e rotinas de automação DOM ficam desacoplados em `scripts/selectors.json` e `scripts/receita_simples.js`, copiados para o diretório de saída no build para manutenção rápida sem recompilar o executável.
- **Comentários estratégicos:** Comentar o *porquê* de decisões críticas de negócio e infraestrutura (como limpeza do cookie HTTP 431, layout do `Simples.zip` em `ISO-8859-1`, regras de triagem e pausas do modo copiloto). Evitar comentários redundantes que apenas repetem o código.

---

## 4. Fluxo entre Ambientes de Trabalho

| Ambiente | Responsabilidade Principal | Sincronização |
| :--- | :--- | :--- |
| **macOS Pessoal** | Arquitetura, `Simnac.Core`, `Simnac.Tests`, documentação, scripts e estrutura XAML | Git / GitHub |
| **Windows Pessoal** | Compilação WinUI 3 local, ajustes visuais e validação real no portal da Receita via WebView2 | Git / GitHub |
| **Windows Corporativo** | Execução operacional e validação em ambiente restrito (sem Git) | Download `.zip` do repositório ou artefato compilado |

Todo `push` e `pull_request` aciona o workflow `.github/workflows/build-windows.yml` em `windows-latest`, garantindo validação contínua do WinUI 3 mesmo para alterações originadas no macOS.
