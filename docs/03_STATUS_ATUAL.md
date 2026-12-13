# Status Atual — Simnac

**Última atualização:** 2026-12-13 — [Felipe S]  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir cada fase ou atingir o limite, mover registros antigos para `docs/historico/CHANGELOG_ARQUIVO.md`.

---

## Fase Atual

**Fases 1 a 5.2 concluídas no ambiente macOS** → Próxima etapa: **Validação ao vivo no Windows (CI + Windows Pessoal + Windows Corporativo)**.

---

## Em Andamento

- *(Nenhuma pendência de implementação no macOS — pronto para push no GitHub e validação no Windows).*

---

## Concluído (Recente)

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
