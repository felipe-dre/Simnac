# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Etapa C.1: Descoberta Automática, Download Resiliente e Controle de Versão do `Simples.zip`

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. **Camada Core (`Simnac.Core`, `net8.0` multiplataforma):**
   - Novos modelos em `Models/BaseReceitaModels.cs`: `FonteBaseReceita`, `BaseReceitaDisponivel`, `RegistroBaseReceitaLocal`, `BaseDownloadProgress`, `ResultadoVerificacaoBase` e `ResultadoAtualizacaoBase`.
   - Novo contrato em `Interfaces/IBaseReceitaUpdaterService.cs` e extensão de `ICacheRepository` (`ObterUltimaBaseReceitaAsync` e `SalvarBaseReceitaAsync`) com nova tabela `base_rfb_versoes` em `SqliteCacheRepository.cs`.
   - Novo método em `SimnacStoragePaths.cs` para resolver `%LOCALAPPDATA%\Simnac\base_rfb\Simples.zip`.
   - Novo serviço `Services/BaseReceitaUpdaterService.cs`:
     - Parser de índice HTML da Receita Federal (`AAAA-MM/`) e do mirror Casa dos Dados (`AAAA-MM-DD/`), normalizando a competência canônica em `AAAA-MM`.
     - Política de retentativas leves + fallback automático para o mirror em caso de erro HTTP, timeout ou falha de rede.
     - Download via streaming (`HttpCompletionOption.ResponseHeadersRead`, buffer 80 KB) para `Simples.zip.part`, validação de integridade ZIP (`ZipFile.OpenRead`) antes do rename atômico para `Simples.zip`, suporte a `CancellationToken` (com descarte seguro do `.part`) e reporte contínuo via `IProgress<BaseDownloadProgress>`.
     - Bloqueio de download redundante quando a competência online já está registrada no SQLite e íntegra em disco (exceto quando `forcarAtualizacao = true`).
2. **Camada de Testes (`Simnac.Tests`, `net8.0`):**
   - Novo arquivo `tests/Simnac.Tests/BaseReceitaUpdaterServiceTests.cs` com `HttpMessageHandler` mockado cobrindo parser RFB/Casa dos Dados, fallback automático, bloqueio de download redundante, atualização forçada e cancelamento com limpeza de `.part`.
3. **Camada de Interface (`Simnac.App`, WinUI 3 estrito):**
   - Card completo de gerenciamento da Base Receita Federal em `ConfiguracoesPage.xaml` / `ConfiguracoesViewModel.cs` (competência atual, data, status, `ProgressBar` com MB/%/servidor/velocidade, botões "Verificar e Baixar Base", opção discreta "Forçar re-download" e "Cancelar", e tratamento amigável de erros de rede).
   - Integração automática com `AppUserSettings.CaminhoBaseSimples` e atalho de status na `TriagemPage.xaml` / `TriagemViewModel.cs`.

### Arquivos Impactados
- `src/Simnac.Core/Models/BaseReceitaModels.cs` (novo)
- `src/Simnac.Core/Interfaces/IBaseReceitaUpdaterService.cs` (novo)
- `src/Simnac.Core/Interfaces/ICacheRepository.cs`
- `src/Simnac.Core/Data/SimnacStoragePaths.cs`
- `src/Simnac.Core/Data/SqliteCacheRepository.cs`
- `src/Simnac.Core/Services/BaseReceitaUpdaterService.cs` (novo)
- `tests/Simnac.Tests/BaseReceitaUpdaterServiceTests.cs` (novo)
- `src/Simnac.App/Services/AppServices.cs`
- `src/Simnac.App/ViewModels/ConfiguracoesViewModel.cs` e `src/Simnac.App/Views/ConfiguracoesPage.xaml` / `.cs`
- `src/Simnac.App/ViewModels/TriagemViewModel.cs` e `src/Simnac.App/Views/TriagemPage.xaml` / `.cs`

### Critérios de Aceite
- `dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release` passando 100% (incluindo todos os novos cenários mockados).
- `dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64` com 0 erros e 0 avisos.
- Documentação em `docs/` atualizada com autoria de `[Felipe S]`.

---

## Próximo Ciclo — Validação ao Vivo no Windows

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
