# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 9: Identidade Visual Dow + Transparência Windows 11 e Consolidação Completa da v1.0.7

**Autor:** [Felipe S] — 2026-12-16

### Escopo
1. **Identidade Visual Dow + Transparência Nativa Windows 11 (`Simnac.App` e `Simnac.Instalador`):**
   - Aplicar paleta oficial *Dow Visual Identity Basics* em `src/Simnac.App/App.xaml` (`ThemeDictionaries` Claro e Escuro):
     - **Dow Red** (`#E80033` / hover `#C9002C` / pressed `#A80025`) como cor de destaque primária nos botões de ação, indicadores ativos e barras de progresso.
     - **Dow Slate Gray** (`#5B6770` claro / `#A3B0BA` escuro) e **Dow Blue** (`#135193` claro / `#4A90D9` escuro) como neutros/secundários.
   - Ativar transparência translúcida estilo apps modernos do Windows 11 usando **`DesktopAcrylicBackdrop`** em `MainWindow.xaml` com cartões translúcidos (`CardBackgroundFillColorDefaultBrush` / `LayerFillColorAltBrush` com alfa suave) preservando contraste total nos temas Claro e Escuro.
   - Aplicar a mesma paleta Dow (Dow Red `#E80033`, Dow Slate `#5B6770`, Dow Blue `#135193`, superfícies limpas e faixa de acento) + suporte a transparência DWM Windows 11 no assistente nativo `src/Simnac.Instalador/AssistenteInstalacao.cs`.
2. **Consolidação dos itens pendentes da v1.0.6 (`Simnac.Core` + `Simnac.App`):**
   - Fila local resiliente de publicação pendente por equipe (`sync_publicacao_pendente` em `SqliteCacheRepository.cs` + retry automático em `AppServices.SincronizarEquipeSeConfiguradoAsync` e `ReceitaWebViewService.cs`) para não perder publicações quando o OneDrive/rede estiver temporariamente indisponível.
   - Integrar `EstadoBaseSelecionada.Avaliar(...)` em `DashboardViewModel.cs` e `TriagemViewModel.cs` para exibir corretamente a competência `Simples_MM_AAAA.zip`, origem compartilhada e contagem de registros.
   - Adicionar atalho de validade de **180 dias** (`180d`) em `ConfiguracoesPage.xaml` / `ConfiguracoesViewModel.cs` e exibir versão dinâmica no rodapé de `MainWindow.xaml`.
3. **Empacotamento Final (`v1.0.7`):**
   - Atualizar versão para `1.0.7` em `Simnac.App.csproj`, `Simnac.Instalador.csproj` e `scripts/build-installer-velopack.ps1`, rodar todos os testes e gerar `publish\releases\Instalar-Simnac.exe`.

### Critérios de Aceite
- `dotnet test` passando 100% (incluindo teste de fila pendente de publicação).
- `Simnac.App` (`x64`), `Simnac.Instalador` e `publish\releases\Instalar-Simnac.exe` (`v1.0.7`) compilados com 0 erros.

---

## Próximo Ciclo — Validação Visual e Distribuição v1.0.7 para o Time Contábil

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
