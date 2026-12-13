# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 8.1: Hardening Pragmático de Segurança Corporativa

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. Atualizar `SQLitePCLRaw.bundle_e_sqlite3` para `2.1.14` em `src/Simnac.Core/Simnac.Core.csproj` eliminando a vulnerabilidade `GHSA-2m69-gcr7-jv3q` apontada em `dotnet list package --vulnerable`.
2. Neutralizar *Formula Injection* (`=`, `+`, `-`, `@`) na exportação CSV/Excel em `src/Simnac.Core/Services/ExportadorResultadosService.cs` + teste unitário.
3. Restringir navegação no `WebView2` (`NavigationStarting`) em `src/Simnac.App/Services/ReceitaWebViewService.cs` aos domínios `*.receita.fazenda.gov.br` e `*.hcaptcha.com` e validar `selectors.json` antes de injetar.
4. Validar e normalizar `CnpjCompleto` ao importar arquivos `.jsonl` da pasta compartilhada em `src/Simnac.Core/Services/TeamSyncService.cs`.
5. Adicionar `permissions: contents: read` no workflow `.github/workflows/build-windows.yml`.

### Critérios de Aceite
- `dotnet list Simnac.sln package --vulnerable --include-transitive` com **0 vulnerabilidades**.
- `dotnet test` (100% aprovado) e `dotnet build Simnac.App` com 0 erros e 0 avisos.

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
