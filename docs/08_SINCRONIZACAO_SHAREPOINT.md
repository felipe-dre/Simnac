# Sincronização Compartilhada via SharePoint / OneDrive — Simnac

**Autor:** [Felipe S]  
**Data:** 2026-12-13  
**Última atualização:** 2026-12-13 — [Felipe S]

Este documento explica a arquitetura da **Pasta Compartilhada da Equipe (SharePoint / OneDrive)** no Simnac, como funciona a consolidação frequente sem gerar conflitos no OneDrive e o passo a passo exato para criar e subir a estrutura no **Windows Corporativo**.

---

## 1. Por que o banco `simnac.db` NÃO fica direto no SharePoint?

O SQLite (`simnac.db`) usa arquivos binários mutáveis (`simnac.db`, `simnac.db-wal`, `simnac.db-shm`). Se dois computadores escrevessem no mesmo `.db` sincronizado pelo OneDrive ao mesmo tempo, o OneDrive geraria arquivos duplicados de conflito (`simnac-PC-MARIA.db`) ou corromperia a base.

Para resolver isso com **zero risco de corrupção e zero custo de servidor**, o Simnac adota o padrão **Append-Only + Snapshots Imutáveis + SQLite Local**:
- Cada computador mantém seu próprio **`simnac.db` local** em `%LOCALAPPDATA%\Simnac\simnac.db` (rápido e 100% seguro).
- A pasta do SharePoint sincronizada pelo OneDrive troca apenas arquivos **`.jsonl` imutáveis** (cada arquivo é gravado uma única vez e nunca é editado por outro computador).

---

## 2. Estrutura da Pasta Compartilhada (`BaseSimnac`)

```text
BaseSimnac\
├── LEIA-ME.txt
├── base_mensal\
│   └── Simples.zip                              ← Base mensal da Receita (1 pessoa atualiza, todos usam)
├── consultas\
│   ├── 2026-12-13_164500_MARIA_a8f2c1.jsonl     ← Delta imutável publicado por Maria
│   └── 2026-12-13_165210_JOAO_91bc04.jsonl      ← Delta imutável publicado por João
├── consolidado\
│   └── consolidado_2026-12-13_170000_9f3c10.jsonl ← Snapshot consolidado único (limpa consultas\)
└── atualizacoes\
    ├── Simnac-win-Setup.exe                     ← Instalador para novos membros do time
    ├── releases.win.json                        ← Feed de atualização automática (Velopack)
    └── Simnac-1.0.0-full.nupkg
```

---

## 3. Como funciona o Ciclo de Sincronização e Consolidação Frequente

### 3.1. Entrada (Pull) — Automática ao abrir o app e antes de analisar planilhas
1. Sempre que o usuário **abre o Simnac** ou clica em **Analisar Planilha**, o `TeamSyncService` lê os arquivos `.jsonl` novos em `consolidado\` e `consultas\`.
2. O SQLite local mantém a tabela `sync_arquivos_importados` com `(nome_arquivo, tamanho_bytes)` para nunca reler arquivos já processados (execução instantânea).
3. **Regra Last-Write-Wins (`MesclarCacheMaisRecenteAsync`):** se dois colegas consultaram o mesmo CNPJ em horários diferentes, o banco local **sempre mantém a consulta com `ultima_verificacao_utc` mais recente**, preservando também os detalhes completos de `+ Mais informações`.

### 3.2. Saída (Push) — Automática ao finalizar ou pausar consultas na Receita
1. Ao finalizar (ou mesmo ao pausar!) a fila de consultas na tela **2. Consultar na Receita**, o Simnac grava os CNPJs consultados naquela sessão em um **novo arquivo único** dentro de `consultas\`:
   `AAAA-MM-DD_HHmmss_<USUARIO>_<HASH6>.jsonl`
2. O arquivo é escrito primeiro em `.tmp` e renomeado atomicamente para `.jsonl`, garantindo que o OneDrive só sincronize arquivos completos.
3. Como nenhum PC altera o arquivo de outro PC, o OneDrive **nunca** gera arquivos de conflito.

### 3.3. Consolidação Frequente Segura (`consolidado\`)
Para evitar o acúmulo de centenas de arquivos pequenos em `consultas\`, o Simnac executa a consolidação automaticamente **na abertura do app** e **ao terminar lotes**, sempre que houver **3 ou mais arquivos elegíveis** em `consultas\` (ou quando o usuário clicar em **Sincronizar e Consolidar Agora**):
1. **Margem de segurança contra delay do OneDrive (2 minutos):** na consolidação automática, apenas arquivos de `consultas\` gravados há mais de 2 minutos são absorvidos, garantindo que nenhum arquivo em trânsito no OneDrive seja tocado.
2. **Novo snapshot imutável:** o Simnac combina o snapshot anterior de `consolidado\` com os deltas elegíveis de `consultas\` (deduplicando por `CNPJ` e mantendo sempre a data mais recente + detalhes `+ Mais informações`) e grava um **novo arquivo** `consolidado_AAAA-MM-DD_HHmmss_<HASH6>.jsonl`.
3. **Limpeza segura:** somente após gravar e fechar o novo snapshot, o Simnac remove os deltas absorvidos de `consultas\` e o snapshot anterior substituído.
4. **E se dois PCs consolidarem no mesmo segundo?** Ambos criam arquivos `consolidado_*_<HASH>.jsonl` com nomes distintos (zero conflito no OneDrive!) e a próxima abertura unifica os dois em um único arquivo novamente.

### 3.4. Compartilhamento Automático do `Simples.zip` e das Atualizações do App
- Se existir `base_mensal\Simples.zip` na pasta conectada e o usuário ainda não tiver configurado uma base local, o Simnac passa a usar automaticamente esse `Simples.zip` compartilhado.
- Se existir `atualizacoes\releases.win.json` (ou `RELEASES`), o Simnac aponta automaticamente a origem de auto-update do Velopack para essa pasta interna, permitindo atualizar o time inteiro via SharePoint mesmo com o repositório GitHub privado.

---

## 4. Passo a Passo no Windows Corporativo (Criar e Arrastar para o SharePoint)

### Etapa 1 — Criar a estrutura pronta `BaseSimnac` (2 formas)
- **Forma A (pelo próprio Simnac):** abra **Configurações → Geral e Base Mensal** → clique em **Criar Estrutura Pronta para SharePoint** e escolha a sua Área de Trabalho (ou Documentos).
- **Forma B (pelo script PowerShell no Windows Corporativo):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\criar-estrutura-sharepoint.ps1
  ```
  O script cria a pasta `BaseSimnac` na Área de Trabalho já contendo as 4 subpastas (`base_mensal`, `consultas`, `consolidado`, `atualizacoes`), arquivos `NAO_REMOVER_ESTRUTURA.txt` (para que o SharePoint aceite subir pastas vazias ao arrastar pelo navegador) e o `LEIA-ME.txt`.

### Etapa 2 — Preencher inicialmente (opcional, recomendado)
Antes de subir ao SharePoint (ou logo depois de sincronizar):
1. Copie o `Simples.zip` do mês atual para dentro de `BaseSimnac\base_mensal\Simples.zip`.
2. Copie o conteúdo de `publish\releases\` (`Simnac-win-Setup.exe`, `releases.win.json`, `RELEASES`, `Simnac-1.0.0-full.nupkg`) para dentro de `BaseSimnac\atualizacoes\`.

### Etapa 3 — Arrastar para o SharePoint
1. Abra a biblioteca de documentos da sua equipe no **SharePoint** pelo navegador.
2. **Arraste a pasta `BaseSimnac` inteira** para dentro do SharePoint e aguarde o upload concluir.
3. Confirme que os membros da equipe contábil possuem permissão de **Edição/Colaboração** na pasta `BaseSimnac` (necessária para publicar em `consultas\` e consolidar em `consolidado\`).

### Etapa 4 — Configurar cada PC do time (1 minuto por pessoa)
1. No navegador, cada pessoa abre a pasta `BaseSimnac` no SharePoint e clica no botão **Sincronizar** (OneDrive).
   - *Dica:* clicar com o botão direito na pasta sincronizada no Windows Explorer e marcar **"Sempre manter neste dispositivo"** evita atraso de download sob demanda do OneDrive.
2. Executar **`Simnac-win-Setup.exe`** (disponível em `BaseSimnac\atualizacoes\`) para instalar o Simnac sem senha de administrador.
3. Na **1ª abertura do Simnac**, aparecerá a janela **"Bem-vindo ao Simnac!"**:
   - Clicar em **Selecionar Pasta do SharePoint** e escolher a pasta `BaseSimnac` sincronizada pelo OneDrive.
4. Pronto! A partir daí, toda abertura do app e todo lote consultado sincronizam e consolidam automaticamente para toda a equipe.
