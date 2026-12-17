# Planejamento — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-17  
**Regra:** Manter este arquivo abaixo de 200 linhas. Ao concluir uma fase, mover o plano detalhado para `docs/historico/PLANOS_CONCLUIDOS.md`.

---

## Roadmap Macro

- **Fases 1 a 9.2 (`v1.0.0` → `v1.0.12`):** Concluídas em 2026-12-13 a 2026-12-16 — `[Felipe S]`. *(Histórico arquivado em `docs/historico/PLANOS_CONCLUIDOS.md`).*

---

## Plano Ativo — Fase 10 (`v1.1.0`): Migração para .NET 10 + Adequação ao Dow DevSecOps C# Coding Guidelines

**Autor:** [Felipe S] — 2026-12-17

### Análise das Diretrizes (`docs/GuideLine/`)
A pasta `docs/GuideLine/` contém as 37 regras oficiais do **Dow DevSecOps — C# Coding Guidelines** (`[01]`–`[37]`) e referência visual do instalador DM&T (`IMG_9905.JPG`). Principais pontos aplicáveis ao Simnac:
1. **Formatação e Organização (`[01]`–`[04]`):** 4 espaços sem tabs, chaves Allman obrigatórias mesmo em blocos de 1 linha, máximo 1 instrução/atribuição por linha, `using System.*` primeiro e em ordem alfabética, ordem padrão de modificadores e membros.
2. **Nomenclatura e Documentação (`[05]`–`[17]`):** `PascalCase` para tipos/membros públicos, `_camelCase` para campos privados/internos, `camelCase` para parâmetros/locais, XML docs (`/// <summary>`) em tipos/métodos públicos, documentação de *thread-safety* (`[15]`) e comentários de linha única sempre na linha acima (`[17]`).
3. **Design e Programação (`[18]`–`[37]`):** aliases nativos do C# (`int`, `string`), constantes nomeadas no lugar de números mágicos (`[22]`), validação de parâmetros (`[25]`), `using` para `IDisposable` (`[26]`), preservação de `InnerException` (`[27]`), **`IHttpClientFactory` para requisições HTTP resilientes (`[30]`)**, coleções restritivas (`IReadOnlyList`/`IEnumerable`) (`[31]`), sufixo `Async` em métodos assíncronos (`[35]`) e 1 classe principal por arquivo em `PascalCase` (`[37]`).

### Escopo da Execução
1. **Migração completa de `.NET 8` → `.NET 10`:**
   - Atualizar `Simnac.Core`, `Simnac.App` (`net10.0-windows10.0.19041.0`), `Simnac.Instalador` (`net10.0-windows`) e `Simnac.Tests` para `.NET 10` (`net10.0`).
   - Atualizar `.github/workflows/build-windows.yml` (`dotnet-version: '10.0.x'`), `scripts/build-installer-velopack.ps1`, `scripts/publish-windows-x64.ps1` e `docs/05_STACK_TECNOLOGICA.md`.
2. **Adequação ao Dow DevSecOps C# Coding Guidelines (`[01]`–`[37]`):**
   - Criar `.editorconfig` na raiz do repositório codificando as regras de formatação, chaves, `usings`, modificadores e nomenclatura.
   - Implementar **`IHttpClientFactory`** (`Microsoft.Extensions.Http`) em `BaseReceitaUpdaterService.cs` e `AppServices.cs` (Regra `[30]`), mantendo compatibilidade total com os testes unitários.
   - Eliminar instruções múltiplas na mesma linha (`CacheViewModel.cs`), comentários ao final da linha (`[17]`) e números mágicos (`[22]`) em `ReceitaWebViewService.cs`, além de adicionar documentação de *thread-safety* (`[15]`) nos serviços críticos.
   - Alinhar rodapé do instalador (`AssistenteInstalacao.cs`) para exibir `Simnac 1.1.0 · Desenvolvido por DM&T`.
3. **Empacotamento e Validação (`v1.1.0`):**
   - Executar todos os testes unitários em `.NET 10`, compilar `Simnac.App` (`win-x64`) e gerar `publish\releases\Instalar-Simnac.exe` (`v1.1.0`).

### Critérios de Aceite
- Todos os projetos compilando em `.NET 10` com 0 erros.
- `dotnet test` passando 100% em `.NET 10` (incluindo cobertura para `IHttpClientFactory`).
- `Instalar-Simnac.exe` (`v1.1.0`) gerado e pronto para validação.
