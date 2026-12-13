# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 5.1:** Concluídas no escopo macOS em 2026-12-13 — `[Felipe S]`.
- **Fase 5.2 — Renomeação Global para Simnac:** Concluída em 2026-12-13 — `[Felipe S]`. *(Todos os planos concluídos foram arquivados em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 6: Experiência Contábil Intuitiva, Extração "+ Mais informações" e Relatórios Personalizáveis

**Autor:** [Felipe S] — 2026-12-13

### Escopo
1. **Extração Completa (`+ Mais informações`) e Correção do Parser IBS/CBS (`Simnac.Core` + `scripts/`):**
   - Atualizar `scripts/selectors.json` e `scripts/receita_simples.js` com `expandMoreInfo(config)` para clicar automaticamente no botão **`+ Mais informações`** na tela de resultado da Receita antes da leitura do texto.
   - Atualizar `ReceitaWebViewService.cs` para expandir `+ Mais informações` e persistir todos os detalhes estruturados (`DetalhesConsultaPortal`) em `empresas_cache` e `itens_fila`.
   - Refatorar `ResultadoReceitaParser.cs` com base no HTML/texto real da Receita Federal:
     - Corrigir a classificação de IBS e CBS lendo `Situação no Regime Regular do IBS:` e `Situação no Regime Regular da CBS:` separadamente (evitando falso positivo quando ambos constam como `Não optante`).
     - Extrair `SituacaoSimplesTexto`, `SituacaoSimeiTexto`, `SituacaoIbsTexto`, `SituacaoCbsTexto`, `PeriodosAnterioresSimples`, `PeriodosAnterioresSimei`, `PeriodosAnterioresIbsCbs`, `EventosFuturosSimples`, `EventosFuturosSimei`, `EventosFuturosIbsCbs` e `PeriodosMeiTac`.
   - Migração segura e retrocompatível do schema SQLite (`ALTER TABLE ... ADD COLUMN` condicional em `SqliteCacheRepository.InicializarAsync`) preservando bancos já existentes.
2. **Exportação Personalizável de Lotes e da Base Consultada (`Simnac.Core` + `Simnac.App`):**
   - Criar `ExportacaoColunasConfig` (persistido em `AppUserSettings` / `settings.json`) permitindo ao usuário escolher exatamente quais colunas gerar no Excel (`.xlsx`) e no CSV.
   - Expandir `ExportadorResultadosService` para exportar tanto lotes (`ItemFilaConsulta`) quanto a base de empresas consultadas — **completa ou apenas os registros filtrados** (`RegistroCacheEmpresa`), traduzindo todos os status para português claro.
3. **Redesign Didático Voltado para Contabilidade (Zero Jargão Técnico) + Centralização (`Simnac.App`):**
   - **Menu lateral limpo e intuitivo:** *Visão Geral*, *1. Analisar Planilha*, *2. Consultar na Receita*, *Empresas Consultadas*, *Ajuda* e *Configurações*.
   - **Centralização simétrica em todas as telas com rolagem:** encapsular conteúdo em `<Grid Padding="32,24,32,32">` dentro do `<ScrollViewer HorizontalScrollMode="Disabled">` com `MaxWidth` centralizado, corrigindo definitivamente o deslocamento à direita na tela de Configurações.
   - **Configurações em Abas (`Pivot`):**
     - *Geral e Base Mensal* (atualização `Simples.zip`, validade das consultas, empresas novas, tema);
     - *Personalizar Planilha* (seleção das colunas do relatório + presets "Essencial" e "Completo");
     - *Avançado* (intervalo entre consultas, limpeza de sessão, alerta sonoro, escolha manual do arquivo e pastas locais).
   - **Fluxo guiado em linguagem contábil:**
     - Em *Analisar Planilha*: passo 1 (status da base mensal da Receita + alerta se desatualizada), passo 2 (subir planilha Excel/CSV), passo 3 (frase didática: *"Você importou X CNPJs: Y já foram identificados pela base mensal / histórico e Z serão consultados no portal"* + botão direto para iniciar consulta ou já exportar o lote).
     - Em *Consultar na Receita*: botões claros de Iniciar, Pausar e Exportar Excel/CSV (deixando claro que é possível exportar mesmo pausando), sem jargões técnicos (`WebView2`, `HTTP 431`, `jitter`, `scripts/...`).
     - Em *Empresas Consultadas*: filtros contábeis claros + botões **Exportar Filtradas (Excel)** e **Exportar Base Completa (Excel)**.
     - Nova tela **Ajuda (`AjudaPage.xaml`)**: guia passo a passo explicando como usar o Simnac, a lógica da base mensal da Receita (`Simples.zip`), o significado de IBS/CBS e o que fazer quando surgir verificação de segurança.
4. **Testes Unitários (`Simnac.Tests`):**
   - Atualizar e expandir `ResultadoReceitaParserTests.cs`, `ExportadorResultadosServiceTests.cs` e `SqliteCacheRepositoryTests.cs` cobrindo o texto real da Receita com `+ Mais informações`, IBS/CBS `Não optante` vs `Optante` e exportação com colunas personalizadas + base filtrada.

### Arquivos Impactados
- `scripts/selectors.json`, `scripts/receita_simples.js`
- `src/Simnac.Core/Models/RegistroCacheEmpresa.cs`, `src/Simnac.Core/Models/DetalhesConsultaPortal.cs` (novo), `src/Simnac.Core/Models/ExportacaoColunasConfig.cs` (novo)
- `src/Simnac.Core/Interfaces/ICacheRepository.cs`, `src/Simnac.Core/Interfaces/IOrquestradorTriagemService.cs`
- `src/Simnac.Core/Data/SqliteCacheRepository.cs`
- `src/Simnac.Core/Services/ResultadoReceitaParser.cs`, `src/Simnac.Core/Services/ExportadorResultadosService.cs`, `src/Simnac.Core/Services/OrquestradorTriagemService.cs`
- `src/Simnac.App/Services/AppSettingsService.cs`, `src/Simnac.App/Services/ReceitaWebViewService.cs`
- `src/Simnac.App/MainWindow.xaml` / `.cs`
- `src/Simnac.App/Views/` e `ViewModels/`: `DashboardPage`, `TriagemPage`, `MotorWebViewPage`, `CachePage`, `ConfiguracoesPage`, `AjudaPage` (nova)
- `tests/Simnac.Tests/ResultadoReceitaParserTests.cs`, `ExportadorResultadosServiceTests.cs`, `SqliteCacheRepositoryTests.cs`

### Critérios de Aceite
- `dotnet test tests/Simnac.Tests/Simnac.Tests.csproj -c Release` passando 100%.
- `dotnet build src/Simnac.App/Simnac.App.csproj -c Release -p:Platform=x64 -r win-x64` com 0 erros e 0 avisos.
- Telas centralizadas, linguagem sem jargão técnico nas telas principais, configurações em abas com personalização de colunas e captura completa de `+ Mais informações`.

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
