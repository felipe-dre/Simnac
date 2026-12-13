# Guia de Continuidade no Windows — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-13 — [Felipe S]

Este guia orienta a retomada imediata do desenvolvimento no **Windows Pessoal** após a conclusão integral das Fases 1 a 5.2 realizadas no macOS. Siga as etapas na ordem abaixo.

---

## 1. Leitura Obrigatória Antes de Qualquer Alteração

Leia os documentos abaixo nesta sequência para contexto completo do repositório:

1. `docs/00_REGRAS_E_PADROES.md` — regras de governança, autoria (`[Felipe S]` / `[Felipe Santos]`, data `AAAA-MM-DD`), limite de 200 linhas e padrão WinUI 3 estrito (`Microsoft.UI.Xaml`, sem WPF/UWP).
2. `docs/01_ARQUITETURA.md` — arquitetura híbrida em 3 camadas (DuckDB + SQLite + WebView2) e layout verificado do `Simples.zip`.
3. `docs/03_STATUS_ATUAL.md` — estado atual das entregas e pendências imediatas.
4. `docs/02_PLANEJAMENTO.md` — plano ativo e checklist do ciclo atual no Windows.
5. `docs/04_DECISOES_TECNICAS.md`, `docs/05_STACK_TECNOLOGICA.md` e `docs/06_ESTRUTURA_E_ARQUIVOS.md` — ADRs, versões exatas dos pacotes e mapa completo de pastas/arquivos.

> **Lembrete de Governança:** Antes de implementar qualquer ajuste ou correção nova, registre o plano em `docs/02_PLANEJAMENTO.md`. Ao concluir, atualize `docs/03_STATUS_ATUAL.md` (e `05_STACK_TECNOLOGICA.md` / `06_ESTRUTURA_E_ARQUIVOS.md` se houver novos pacotes ou arquivos).

---

## 2. Preparação do Ambiente no Windows Pessoal

Pré-requisitos:
- **.NET 8 SDK** (`8.0.x`)
- **Microsoft Edge WebView2 Runtime** (nativo no Windows 11)
- **Git** configurado

Comandos iniciais de validação local:

```powershell
git pull origin main
dotnet restore Simnac.sln
dotnet test tests\Simnac.Tests\Simnac.Tests.csproj -c Release
dotnet build src\Simnac.App\Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64
```

Para executar o aplicativo compilado localmente:

```powershell
.\src\Simnac.App\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\Simnac.App.exe
```

*(Também pode abrir `Simnac.sln` no Visual Studio 2022 selecionando a plataforma `x64`).*

---

## 3. Roteiro de Validação e Próximas Tarefas no Windows

Execute os itens abaixo em sequência, corrigindo eventuais problemas encontrados e registrando cada entrega em `docs/03_STATUS_ATUAL.md`:

### Etapa A — Validação de Build, CI e Testes Unitários
- [ ] Verificar o status do workflow `.github/workflows/build-windows.yml` em `Actions` no GitHub.
- [ ] Caso haja qualquer aviso ou erro do compilador XAML WinUI 3 (`x:Bind`, `MicaBackdrop`, `NumberBox`, `WebView2`, etc.), corrigir em `src/Simnac.App/` mantendo `WindowsPackageType=None` e `WindowsAppSDKSelfContained=true`.
- [ ] Confirmar todos os testes de `tests/Simnac.Tests/` passando 100% (incluindo DuckDB em `.zip` `ISO-8859-1`, SQLite, importação XLSX/CSV, parser e exportação).

### Etapa B — Validação Visual das 5 Telas WinUI 3
Comparar a renderização real de `Simnac.App` com a referência visual em `design/interface/` (se quiser abrir o protótipo lado a lado: `cd design\interface && npm install && npm run dev`):
- [ ] **Shell (`MainWindow`):** efeito Mica, barra lateral `NavigationView`, alternância rápida Claro/Escuro, rodapé `SQLite + DuckDB prontos`.
- [ ] **Dashboard:** 4 KPIs, funil da arquitetura em 3 camadas e tabela de lotes recentes.
- [ ] **Triagem Offline:** seleção de lote (`.csv`/`.txt`/`.xlsx`) e `Simples.zip` via `FileOpenPicker` Unpackaged (`InitializeWithWindow`), presets `30d`/`60d`/`90d` e 6 cards de resumo.
- [ ] **Motor WebView2:** barra de comando, pills de cookie HTTP 431 / cadência, split 70/30 (`WebView2` + `Fila ao Vivo`) e `InfoBar` Modo Copiloto.
- [ ] **Cache Local & Configurações:** busca/filtros de validade, salvamento em `%LOCALAPPDATA%\Simnac\settings.json` e botões de cópia de caminhos.

### Etapa C — Teste Real da Camada 1 + Camada 2 (DuckDB + SQLite)
- [ ] Colocar o arquivo real `Simples.zip` na pasta local `Temp/` (ignorada no `.gitignore`).
- [ ] Importar uma planilha/CSV de amostra (ex.: 50 a 200 CNPJs reais variados — Optantes, Não Optantes, MEI e CNPJs com zero à esquerda).
- [ ] Validar tempo de extração inicial (reaproveitamento do cache em `%LOCALAPPDATA%\Simnac\base_rfb\`) e tempo da junção DuckDB.
- [ ] Validar que uma segunda execução do mesmo lote reaproveita o cache SQLite (`%LOCALAPPDATA%\Simnac\simnac.db`).

### Etapa D — Calibração ao Vivo do Motor WebView2 (Portal da Receita Federal)
Alvo oficial: `http://www8.receita.fazenda.gov.br/SimplesNacional/aplicacoes.aspx?id=21`
- [ ] Abrir o **Motor WebView2** com um lote pequeno de optantes do Simples (ex.: 5 a 10 CNPJs).
- [ ] Inspecionar o DOM real da página da Receita Federal (incluindo eventual `iframe` de Consulta Optantes) e calibrar os seletores em **`scripts/selectors.json`** e **`scripts/receita_simples.js`** — **nunca** chumbar seletores no código C#.
- [ ] Conferir o texto real exibido pela Receita para **Regime Regular de IBS/CBS** e ajustar `src/Simnac.Core/Services/ResultadoReceitaParser.cs` + testes em `tests/Simnac.Tests/ResultadoReceitaParserTests.cs` se o fraseado oficial variar.
- [ ] Confirmar que a limpeza de `.AspNetCore.Mvc.CookieTempDataProvider` via `CoreWebView2CookieManager` evita erro `HTTP 431` em consultas sequenciais.
- [ ] Confirmar o **Modo Copiloto**: ao surgir hCaptcha, a fila pausa automaticamente, exibe a `InfoBar`, emite o alerta sonoro discreto e retoma sozinha assim que o resultado carregar após resolução manual.

### Etapa E — Exportação e Empacotamento para Windows Corporativo
- [ ] Testar exportação CSV (UTF-8 com BOM, `;`) e Excel `.xlsx` abrindo no Microsoft Excel e verificando que zeros à esquerda nos CNPJs permanecem intactos.
- [ ] Gerar o pacote portátil Unpackaged com:
  ```powershell
  pwsh -ExecutionPolicy Bypass -File .\scripts\publish-windows-x64.ps1
  ```
- [ ] Confirmar que a pasta `publish\Simnac-win-x64` contém `Simnac.App.exe` e `scripts\receita_simples.js` + `scripts\selectors.json`, e abre normalmente sem exigir certificado MSIX.

---

## 4. Implantação no Windows Corporativo e Recomendações para TI

Este roteiro cobre tanto a **instalação para o time contábil** quanto os ajustes opcionais com o **TI da empresa** para eliminar avisos de segurança e habilitar atualizações automáticas internas.

### 4.1. Instalação para cada pessoa do time (sem senha de administrador)
1. Entregar o arquivo único **`Simnac-win-Setup.exe`** (gerado em `publish\releases\` via `scripts\build-installer-velopack.ps1` ou baixado do artefato `Simnac-win-x64-installer` no GitHub Actions).
2. Ao executar pela primeira vez, caso o Windows Defender SmartScreen exiba a tela azul *"O Windows protegeu o computador"*:
   - Clicar em **Mais informações** → **Executar assim mesmo**.
   - Esse aviso ocorre apenas na 1ª execução enquanto o executável não possuir certificado digital de assinatura de código.
3. O instalador instala automaticamente no perfil do usuário (`%LOCALAPPDATA%\Simnac`), sem exigir privilégios de administrador, e cria os atalhos na **Área de Trabalho** e no **Menu Iniciar** com o ícone oficial.
4. Os dados do usuário (`simnac.db`, `settings.json`, logs e `base_rfb\Simples.zip`) ficam isolados em `%LOCALAPPDATA%\Simnac\` e são preservados intactos em futuras atualizações.

### 4.2. O que o TI Corporativo pode fazer (gratuito, sem comprar certificado)
Para remover completamente o aviso do Windows SmartScreen em todas as máquinas da empresa e evitar bloqueios de antivírus/EDR:
1. **Opção A — Certificado Interno da CA da Empresa (Active Directory / AD CS):**
   - Solicitar ao TI um certificado interno de *Code Signing* (`.pfx`) emitido pela Autoridade Certificadora da empresa (custo zero, já confiado por todos os PCs do domínio).
   - Assinar automaticamente durante a geração do instalador passando `-SignParams` ao script:
     ```powershell
     powershell -ExecutionPolicy Bypass -File .\scripts\build-installer-velopack.ps1 -Version 1.0.1 -SignParams '/f "C:\caminho\certificado.pfx" /p "SENHA" /tr http://timestamp.digicert.com /td sha256 /fd sha256'
     ```
2. **Opção B — Liberação via GPO / Intune / Microsoft Defender:**
   - Caso não use certificado interno, o TI pode liberar o hash/assinatura autoassinada do `Simnac-win-Setup.exe` e a pasta `%LOCALAPPDATA%\Simnac` na política do Defender/Intune.

### 4.3. Como configurar Atualizações Automáticas para o Time (Velopack)
O Simnac suporta **2 modos de atualização automática** (configuráveis em **Configurações → Avançado → Origem das atualizações automáticas**):
- **Pasta Compartilhada na Rede da Empresa (recomendado quando o repositório GitHub é privado ou há proxy corporativo):**
  1. Criar uma pasta na rede com permissão de leitura para o time (ex.: `\\servidor\fiscal\Simnac\releases`).
  2. Configurar esse caminho em **Configurações → Avançado → Origem das atualizações automáticas**.
  3. A cada nova versão (ex.: `1.0.1`), rodar `scripts\build-installer-velopack.ps1 -Version 1.0.1` e copiar todo o conteúdo de `publish\releases\` (`releases.win.json`, `.nupkg`, `Simnac-win-Setup.exe`) para a pasta da rede.
  4. No Simnac, basta cada pessoa clicar em **Configurações → Verificar Atualizações → Baixar e Atualizar Agora**.
- **GitHub Releases (padrão quando o repositório de releases é público):**
  - Manter a URL padrão `https://github.com/felipe-dre/Simnac` e anexar os arquivos de `publish\releases\` em uma Release no GitHub.

### 4.4. Desenvolvimento contínuo no PC Corporativo
- O repositório inclui `nuget.config` na raiz apontando para `https://api.nuget.org/v3/index.json`, garantindo `dotnet restore Simnac.sln` automático mesmo quando o `.NET 8 SDK` é instalado apenas no perfil do usuário (sem Visual Studio).

---

## 5. Sincronização de Volta ao Repositório

Ao finalizar cada bloco de validação/ajustes no Windows:
1. Atualizar `docs/03_STATUS_ATUAL.md` (assinando `[Felipe S]` ou `[Felipe Santos]` + data `AAAA-MM-DD`).
2. Confirmar que `Temp/`, `*.db`, `*.zip` e `publish/` continuam fora do `git status`.
3. Fazer `git add`, `git commit` (sem menções externas proibidas) e `git push origin main`.
