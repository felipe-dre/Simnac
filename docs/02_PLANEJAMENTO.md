# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 6.1: Barra de Título Dedicada, Notificações Nativas, ETA/Rolagem da Fila e Total da Base Mensal

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. **Barra de Título Dedicada (`MainWindow.xaml` / `.cs`):**
   - Reservar faixa superior dedicada de `32px` (`AppTitleBar` + `SetTitleBar`) acima do `NavigationView`, impedindo que qualquer `ScrollViewer` encoste no botão `X` de fechar.
   - Sincronizar as cores dos botões de janela (`– □ X`) com os temas Claro e Escuro.
2. **Notificações Nativas do Windows (`Services/WindowsNotificationService.cs`):**
   - Usar `Microsoft.Windows.AppNotifications.AppNotificationManager` (compatível com Unpackaged) + `FlashWindowEx` na barra de tarefas para notificar o usuário quando:
     - a fila de consultas na Receita for concluída;
     - houver solicitação de verificação humana (captcha).
3. **Estimativa de Tempo (ETA) e Lista Estável Topo-para-Baixo (`MotorWebViewViewModel` / `MotorWebViewPage` / `ReceitaWebViewService`):**
   - Calcular estimativa inicial de tempo ao selecionar o lote e atualizar dinamicamente o tempo restante durante a execução.
   - Converter `FilaLiveItem` para `ObservableObject` com atualização **in-place** (sem `Clear()` durante a execução), preservando livremente a posição de rolagem do usuário e mantendo a ordenação topo-para-baixo (`Id ASC`) para visualizar o CNPJ atual e os próximos da fila.
4. **Quantidade de Empresas da Base Mensal na Visão Geral (`Simnac.Core` + `DashboardPage`):**
   - Adicionar coluna `total_registros INTEGER NULL` (migração segura) em `base_rfb_versoes` (`SqliteCacheRepository.cs`) e método rápido `ContarRegistrosBaseAsync` em `ITriagemOfflineService` / `DuckDbTriagemOfflineService.cs`.
   - Exibir na **Visão Geral** o total de empresas presentes na Base Mensal da Receita (`Simples.zip`) separadamente de **Empresas Consultadas (Sua Base)**.

### Arquivos Impactados
- `src/Simnac.Core/Models/BaseReceitaModels.cs`
- `src/Simnac.Core/Interfaces/ITriagemOfflineService.cs`, `ICacheRepository.cs`
- `src/Simnac.Core/Data/DuckDbTriagemOfflineService.cs`, `SqliteCacheRepository.cs`
- `src/Simnac.App/Services/WindowsNotificationService.cs` (novo), `AppServices.cs`, `ReceitaWebViewService.cs`
- `src/Simnac.App/MainWindow.xaml` / `.cs`
- `src/Simnac.App/ViewModels/MotorWebViewViewModel.cs`, `DashboardViewModel.cs`
- `src/Simnac.App/Views/MotorWebViewPage.xaml` / `.cs`, `DashboardPage.xaml`
- `tests/Simnac.Tests/DuckDbTriagemOfflineServiceTests.cs`

### Critérios de Aceite
- `dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release` passando 100%.
- `dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64` com 0 erros e 0 avisos.
- Scrollbar nunca sobrepõe o botão `X`; lista da fila rola livremente sem voltar ao topo; ETA visível; notificações nativas integradas; total da base mensal exibido na Visão Geral.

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
