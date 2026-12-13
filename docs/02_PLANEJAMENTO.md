# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 8: Sincronização Compartilhada de Equipe (SharePoint / OneDrive)

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. **Camada Core (`Simnac.Core`, `net8.0` multiplataforma):**
   - Novo contrato `Interfaces/ITeamSyncService.cs` e modelos em `Models/TeamSyncModels.cs`.
   - Extensão de `ICacheRepository` / `SqliteCacheRepository.cs`:
     - Tabela `sync_arquivos_importados` (registra arquivos `.jsonl` já importados para evitar releitura desnecessária).
     - Método `MesclarCacheMaisRecenteAsync` aplicando regra **Last-Write-Wins** (`excluded.ultima_verificacao_utc >= empresas_cache.ultima_verificacao_utc`) para garantir que um arquivo mais antigo nunca sobrescreva uma consulta mais recente.
   - Novo serviço `Services/TeamSyncService.cs`:
     - Cria/valida a estrutura pronta para SharePoint (`base_mensal\`, `consultas\`, `consolidado\`, `atualizacoes\` + `LEIA-ME.txt`).
     - **Publicação imutável (`consultas\`):** grava deltas `AAAA-MM-DD_HHmmss_<USUARIO>_<HASH6>.jsonl` via `.tmp` + rename atômico (nenhum PC sobrescreve arquivo de outro PC).
     - **Importação incremental (`SincronizarEntradaAsync`):** importa `consolidado\*.jsonl` e `consultas\*.jsonl` ainda não processados no SQLite local.
     - **Consolidação frequente segura (`ConsolidarSeNecessarioAsync`):** executada na abertura do app e ao concluir lotes; agrupa arquivos de `consultas\` (com margem de segurança para arquivos recém-sincronizados pelo OneDrive) em um novo snapshot imutável `consolidado\consolidado_AAAA-MM-DD_HHmmss_<HASH6>.jsonl` e remove os deltas absorvidos.
2. **Testes Unitários (`Simnac.Tests`):**
   - `tests/Simnac.Tests/TeamSyncServiceTests.cs` validando criação da estrutura, publicação imutável, regra *Last-Write-Wins* (incluindo `+ Mais informações`) e consolidação frequente.
3. **Camada Desktop (`Simnac.App`, WinUI 3):**
   - Suporte a `FolderPicker` (`InitializeWithWindow`) em `FilePickerService.cs`.
   - Novos campos em `AppUserSettings`: `PastaCompartilhadaEquipe` e `ConfiguracaoInicialConcluida`.
   - Assistente de 1ª abertura (`MainWindow.xaml.cs`) convidando o usuário a apontar a pasta do SharePoint sincronizada (ou seguir em modo individual) e sincronizando automaticamente ao abrir o app.
   - Sincronização automática antes de analisar planilhas (`Orquestrador` / `TriagemViewModel`), publicação + consolidação automática ao concluir/pausar consultas na Receita (`ReceitaWebViewService`) e detecção automática de `base_mensal\Simples.zip` e `atualizacoes\`.
   - Card **Pasta Compartilhada da Equipe (SharePoint / OneDrive)** em `ConfiguracoesPage.xaml` (selecionar pasta, sincronizar/consolidar agora e botão **Criar Estrutura Pronta para SharePoint**).
4. **Script e Documentação Completa:**
   - `scripts/criar-estrutura-sharepoint.ps1` para gerar a pasta `BaseSimnac` pronta para arrastar ao SharePoint no Windows Corporativo.
   - `docs/08_SINCRONIZACAO_SHAREPOINT.md` detalhando toda a arquitetura, regras de consolidação sem conflito e passo a passo completo para o Windows Corporativo.

### Arquivos Impactados
- `src/Simnac.Core/Models/TeamSyncModels.cs` (novo)
- `src/Simnac.Core/Interfaces/ITeamSyncService.cs` (novo), `ICacheRepository.cs`
- `src/Simnac.Core/Data/SqliteCacheRepository.cs`
- `src/Simnac.Core/Services/TeamSyncService.cs` (novo)
- `tests/Simnac.Tests/TeamSyncServiceTests.cs` (novo)
- `src/Simnac.App/Services/FilePickerService.cs`, `AppSettingsService.cs`, `AppServices.cs`, `ReceitaWebViewService.cs`
- `src/Simnac.App/MainWindow.xaml.cs`, `ViewModels/ConfiguracoesViewModel.cs`, `ViewModels/TriagemViewModel.cs`, `Views/ConfiguracoesPage.xaml`
- `scripts/criar-estrutura-sharepoint.ps1` (novo)
- `docs/08_SINCRONIZACAO_SHAREPOINT.md` (novo), `docs/03_STATUS_ATUAL.md`, `docs/04_DECISOES_TECNICAS.md`, `docs/06_ESTRUTURA_E_ARQUIVOS.md`

### Critérios de Aceite
- `dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release` passando 100%.
- `dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64` com 0 erros e 0 avisos.
- Documentação `docs/08_SINCRONIZACAO_SHAREPOINT.md` e script `scripts/criar-estrutura-sharepoint.ps1` prontos para uso no Windows Corporativo.

---

## Próximo Ciclo — Validação em Equipe no SharePoint Corporativo

**Responsável previsto:** [Felipe S] / [Felipe Santos]

### Checklist de Validação no Windows Pessoal e Corporativo
1. Fazer `push` do repositório para acionar `.github/workflows/build-windows.yml` em `windows-latest` e confirmar build verde + artefato `Simnac-win-x64-unpackaged`.
2. No **Windows Pessoal**:
   - Compilar e executar `Simnac.App` localmente e comparar as 5 telas WinUI 3 contra o protótipo interativo em `design/interface/`.
   - Testar a triagem offline com `Temp/Simples.zip` real e validar o funil de redução de fila.
   - Executar o Motor WebView2 ao vivo no portal da Receita Federal e calibrar eventuais seletores em `scripts/selectors.json` sem recompilar o executável.
   - Verificar limpeza do cookie `.AspNetCore.Mvc.CookieTempDataProvider`, jitter e retomada automática do Modo Copiloto diante de hCaptcha.
3. No **Windows Corporativo**:
   - Baixar o artefato portátil `Simnac-win-x64-unpackaged` (ou executar `scripts/publish-windows-x64.ps1`) e validar abertura direta de `Simnac.App.exe` sem MSIX.
