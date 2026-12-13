# Status Atual — Simnac

**Última atualização:** 2026-12-13 — [Felipe S]  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir cada fase ou atingir o limite, mover registros antigos para `docs/historico/CHANGELOG_ARQUIVO.md`.

---

## Fase Atual

**Etapa A (Validação de Build e Testes no Windows) concluída** → Próxima etapa: **Etapa B (Validação visual das 5 telas WinUI 3) e Etapa C/D (Triagem real com `Simples.zip` e calibração do Motor WebView2 no portal da Receita)**.

---

## Em Andamento

- Validação ao vivo no Windows Pessoal (`docs/07_GUIA_CONTINUIDADE_WINDOWS.md`).

---

## Concluído (Recente)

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
