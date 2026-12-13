# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 7: Instalador Profissional com Auto-Update (Velopack) e Guia de Implantação Corporativa

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. **Integração Velopack (`Simnac.App`):**
   - Adicionar pacote NuGet `Velopack` (`1.2.161`), `<Version>1.0.0</Version>` e `<DefineConstants>$(DefineConstants);DISABLE_XAML_GENERATED_MAIN</DefineConstants>` em `src/Simnac.App/Simnac.App.csproj`.
   - Criar `src/Simnac.App/Program.cs` com `VelopackApp.Build().Run()` antes da inicialização do WinUI 3 (`ComWrappersSupport` + `Application.Start`).
   - Criar `src/Simnac.App/Services/AppUpdateService.cs` suportando **GitHub Releases** (`GithubSource`), **URL HTTP** ou **pasta compartilhada na rede corporativa** (`SimpleFileSource`), com configuração em `AppUserSettings.OrigemAtualizacaoApp`.
   - Adicionar card **"Atualização do Aplicativo (Simnac)"** em `ConfiguracoesPage.xaml` (aba *Geral e Base Mensal*) com versão atual, verificação de atualizações, barra de progresso e botão **Baixar e Atualizar Agora**, além do campo de origem customizada (GitHub ou pasta de rede `\\servidor\...`) na aba *Avançado*.
2. **Empacotamento do Instalador (`scripts/build-installer-velopack.ps1` + CI):**
   - Criar `scripts/build-installer-velopack.ps1` para publicar `Simnac.App` (`win-x64` self-contained unpackaged) e empacotar via `vpk pack` gerando `Simnac-win-Setup.exe` (com ícone oficial `simnac.ico`, instalação por usuário sem admin, atalhos na Área de Trabalho e Menu Iniciar, e gancho opcional para assinatura digital `-SignParams`).
   - Atualizar `.github/workflows/build-windows.yml` para gerar e anexar o artefato `Simnac-win-x64-installer` (`Simnac-win-Setup.exe` + feed Velopack).
3. **Documentação e Guia do Windows Corporativo (`docs/`):**
   - Adicionar seção completa em `docs/07_GUIA_CONTINUIDADE_WINDOWS.md` detalhando o que o **Windows Corporativo / TI** precisa fazer (SmartScreen na 1ª execução, assinatura gratuita interna via CA corporativa/GPO, distribuição de updates via pasta de rede ou GitHub Releases).
   - Atualizar `docs/03_STATUS_ATUAL.md`, `docs/05_STACK_TECNOLOGICA.md`, `docs/06_ESTRUTURA_E_ARQUIVOS.md` e `docs/04_DECISOES_TECNICAS.md` (`ADR-007`).

### Arquivos Impactados
- `src/Simnac.App/Simnac.App.csproj`
- `src/Simnac.App/Program.cs` (novo)
- `src/Simnac.App/Services/AppUpdateService.cs` (novo), `AppSettingsService.cs`, `AppServices.cs`
- `src/Simnac.App/ViewModels/ConfiguracoesViewModel.cs`, `src/Simnac.App/Views/ConfiguracoesPage.xaml`
- `scripts/build-installer-velopack.ps1` (novo)
- `.github/workflows/build-windows.yml`
- `docs/03_STATUS_ATUAL.md`, `docs/04_DECISOES_TECNICAS.md`, `docs/05_STACK_TECNOLOGICA.md`, `docs/06_ESTRUTURA_E_ARQUIVOS.md`, `docs/07_GUIA_CONTINUIDADE_WINDOWS.md`

### Critérios de Aceite
- `dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release` passando 100% (23/23).
- `dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64` com 0 erros e 0 avisos.
- `scripts/build-installer-velopack.ps1` gerando `publish\releases\Simnac-win-Setup.exe` com sucesso localmente.

---

## Próximo Ciclo — Distribuição para o Time Contábil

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
