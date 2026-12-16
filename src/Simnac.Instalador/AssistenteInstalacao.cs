using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using Simnac.Core.Services;

namespace Simnac.Instalador;

/// <summary>
/// Assistente nativo de instalação do Simnac em 6 etapas:
/// 1) Boas-vindas, 2) Pasta da equipe, 3) Localização, 4) Revisão, 5) Instalando, 6) Tudo pronto.
/// </summary>
public sealed class AssistenteInstalacao : Form
{
    private const string RecursoSetupVelopack = "Simnac.Instalador.Payload.Simnac-win-Setup.exe";

    private static readonly (string Titulo, string Subtitulo)[] Etapas =
    [
        ("Boas-vindas", "Conheça o Simnac"),
        ("Pasta da equipe", "Sincronize com o OneDrive"),
        ("Localização", "Escolha a pasta local"),
        ("Revisão", "Confira suas escolhas"),
        ("Instalando", "Acompanhe o progresso"),
        ("Tudo pronto", "Abra o Simnac")
    ];

    private int _etapaAtual;
    private bool _instalando;
    private bool _instalacaoConcluida;
    private string _pastaEquipeSelecionada = string.Empty;

    private readonly Panel _sidebar;
    private readonly Panel _conteudo;
    private readonly Button _btnCancelar;
    private readonly Button _btnVoltar;
    private readonly Button _btnAvancar;

    private ComboBox? _comboPastaLocal;
    private Label? _lblStatusDeteccao;
    private ProgressBar? _barraProgresso;
    private Label? _lblStatusInstalacao;

    public AssistenteInstalacao()
    {
        Text = "Instalar Simnac";
        ClientSize = new Size(860, 560);
        MinimumSize = new Size(820, 540);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.FromArgb(248, 250, 252);
        Font = new Font("Segoe UI", 9.5f);

        _sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 230,
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(20, 24, 16, 20)
        };

        var painelDireito = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252)
        };

        var rodape = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(28, 12, 28, 12)
        };

        _btnCancelar = new Button
        {
            Text = "Cancelar",
            Width = 96,
            Height = 34,
            Location = new Point(28, 15),
            FlatStyle = FlatStyle.System
        };
        _btnCancelar.Click += (_, _) =>
        {
            if (!_instalando)
            {
                Close();
            }
        };

        _btnAvancar = new Button
        {
            Text = "Avançar →",
            Width = 128,
            Height = 34,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            BackColor = Color.FromArgb(15, 76, 156),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnAvancar.FlatAppearance.BorderSize = 0;
        _btnAvancar.Location = new Point(rodape.Width - _btnAvancar.Width - 28, 15);
        _btnAvancar.Click += async (_, _) => await AvancarAsync();

        _btnVoltar = new Button
        {
            Text = "← Voltar",
            Width = 96,
            Height = 34,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            FlatStyle = FlatStyle.System
        };
        _btnVoltar.Location = new Point(_btnAvancar.Left - _btnVoltar.Width - 10, 15);
        _btnVoltar.Click += (_, _) =>
        {
            if (!_instalando && _etapaAtual > 0 && _etapaAtual < 4)
            {
                _etapaAtual--;
                RenderizarEtapa();
            }
        };

        rodape.Controls.Add(_btnCancelar);
        rodape.Controls.Add(_btnVoltar);
        rodape.Controls.Add(_btnAvancar);

        _conteudo = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(32, 28, 32, 16),
            AutoScroll = true
        };

        painelDireito.Controls.Add(_conteudo);
        painelDireito.Controls.Add(rodape);

        Controls.Add(painelDireito);
        Controls.Add(_sidebar);

        RenderizarEtapa();
    }

    private void RenderizarEtapa()
    {
        RenderizarSidebar();
        _conteudo.Controls.Clear();

        switch (_etapaAtual)
        {
            case 0:
                MontarEtapaBoasVindas();
                break;
            case 1:
                MontarEtapaPastaEquipe();
                break;
            case 2:
                MontarEtapaLocalizacao();
                break;
            case 3:
                MontarEtapaRevisao();
                break;
            case 4:
                MontarEtapaInstalando();
                break;
            case 5:
                MontarEtapaConclusao();
                break;
        }

        AtualizarBotoesRodape();
    }

    private void RenderizarSidebar()
    {
        _sidebar.Controls.Clear();

        var lblApp = new Label
        {
            Text = "Simnac",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            AutoSize = true,
            Location = new Point(20, 20)
        };
        var lblSub = new Label
        {
            Text = "Simples Nacional · IBS/CBS",
            Font = new Font("Segoe UI", 8.25f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(20, 44)
        };
        var lblSecao = new Label
        {
            Text = "CONFIGURAÇÃO INICIAL",
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(20, 78)
        };

        _sidebar.Controls.Add(lblApp);
        _sidebar.Controls.Add(lblSub);
        _sidebar.Controls.Add(lblSecao);

        int y = 108;
        for (int i = 0; i < Etapas.Length; i++)
        {
            bool concluida = i < _etapaAtual || _instalacaoConcluida;
            bool ativa = i == _etapaAtual && !_instalacaoConcluida;

            var badge = new Label
            {
                Text = concluida ? "✓" : (i + 1).ToString(),
                Width = 24,
                Height = 24,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(20, y + 2),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                BackColor = concluida
                    ? Color.FromArgb(29, 78, 216)
                    : ativa ? Color.White : Color.FromArgb(226, 232, 240),
                ForeColor = concluida
                    ? Color.White
                    : ativa ? Color.FromArgb(29, 78, 216) : Color.FromArgb(100, 116, 139)
            };

            var lblTitulo = new Label
            {
                Text = Etapas[i].Titulo,
                Font = new Font("Segoe UI", 9f, ativa ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = ativa ? Color.FromArgb(15, 23, 42) : Color.FromArgb(71, 85, 105),
                AutoSize = true,
                Location = new Point(54, y)
            };

            var lblDesc = new Label
            {
                Text = Etapas[i].Subtitulo,
                Font = new Font("Segoe UI", 8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Location = new Point(54, y + 17)
            };

            _sidebar.Controls.Add(badge);
            _sidebar.Controls.Add(lblTitulo);
            _sidebar.Controls.Add(lblDesc);
            y += 50;
        }

        var lblRodape1 = new Label
        {
            Text = "Instalação para este usuário",
            Font = new Font("Segoe UI", 8f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(20, _sidebar.Height - 56),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        var lblRodape2 = new Label
        {
            Text = "Desenvolvido por DM&T",
            Font = new Font("Segoe UI", 8f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(20, _sidebar.Height - 36),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };

        _sidebar.Controls.Add(lblRodape1);
        _sidebar.Controls.Add(lblRodape2);
    }

    private void MontarCabecalho(string etapaTexto, string titulo, string descricao)
    {
        var lblEtapa = new Label
        {
            Text = etapaTexto,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(71, 85, 105),
            AutoSize = true,
            Location = new Point(32, 24)
        };
        var lblTitulo = new Label
        {
            Text = titulo,
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            AutoSize = true,
            Location = new Point(32, 46)
        };
        var lblDesc = new Label
        {
            Text = descricao,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Color.FromArgb(71, 85, 105),
            MaximumSize = new Size(550, 0),
            AutoSize = true,
            Location = new Point(32, 86)
        };

        _conteudo.Controls.Add(lblEtapa);
        _conteudo.Controls.Add(lblTitulo);
        _conteudo.Controls.Add(lblDesc);
    }

    private void MontarEtapaBoasVindas()
    {
        MontarCabecalho(
            "Etapa 1 de 6 · Boas-vindas",
            "Bem-vindo ao Simnac",
            "Mais clareza para sua rotina fiscal. Consulte o Simples Nacional e o Regime Regular de IBS/CBS em um só lugar.");

        AdicionarCardInfo(136, "Da planilha à resposta", "Importe CNPJs e cruze os dados com a base mensal da Receita Federal.");
        AdicionarCardInfo(208, "Menos consultas, mais agilidade", "Reaproveite resultados recentes e consulte o portal somente quando necessário.");
        AdicionarCardInfo(280, "Resultados que sua equipe compartilha", "Exporte as consultas e organize os arquivos em uma pasta compartilhada.");

        var lblNota = new Label
        {
            Text = "Seus arquivos permanecem no seu computador.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(32, 360)
        };
        _conteudo.Controls.Add(lblNota);
    }

    private void MontarEtapaPastaEquipe()
    {
        MontarCabecalho(
            "Etapa 2 de 6 · Pasta da equipe",
            "Conecte sua equipe",
            "Sincronize a pasta compartilhada para manter as informações disponíveis para toda a equipe.");

        AdicionarCardInfo(134, "1. Abra a pasta compartilhada", "Acesse a pasta do Simnac no SharePoint pelo navegador.");

        string? urlSharePoint = ObterUrlSharePointConfigurada();
        if (!string.IsNullOrWhiteSpace(urlSharePoint))
        {
            var lnk = new LinkLabel
            {
                Text = "Abrir pasta no SharePoint ↗",
                AutoSize = true,
                Location = new Point(46, 198)
            };
            lnk.LinkClicked += (_, _) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(urlSharePoint) { UseShellExecute = true });
                }
                catch
                {
                    // Ignora se não houver navegador padrão.
                }
            };
            _conteudo.Controls.Add(lnk);
        }

        AdicionarCardInfo(226, "2. Adicione ao seu OneDrive", "Selecione \"Add shortcut to OneDrive\" e escolha \"My files\" / \"My Drive\".");
        AdicionarCardInfo(298, "3. Aguarde a sincronização", "Confira se a pasta aparece no Explorador de Arquivos e avance para selecioná-la.");

        var lblDica = new Label
        {
            Text = "Não quer conectar agora? Avance e configure a pasta depois em Configurações.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(51, 65, 85),
            AutoSize = true,
            Location = new Point(32, 376)
        };
        _conteudo.Controls.Add(lblDica);
    }

    private void MontarEtapaLocalizacao()
    {
        MontarCabecalho(
            "Etapa 3 de 6 · Localização",
            "Encontre a pasta local",
            "Informe o caminho da pasta sincronizada no seu computador. Você também pode configurar isso depois.");

        var lblPasta = new Label
        {
            Text = "Pasta da equipe (opcional)",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(32, 140)
        };

        _comboPastaLocal = new ComboBox
        {
            Location = new Point(32, 164),
            Width = 540,
            DropDownStyle = ComboBoxStyle.DropDown,
            Text = _pastaEquipeSelecionada
        };

        var btnProcurar = new Button
        {
            Text = "Procurar pasta",
            Location = new Point(32, 200),
            Width = 120,
            Height = 32
        };
        btnProcurar.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Selecione a pasta compartilhada do Simnac sincronizada pelo OneDrive"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _pastaEquipeSelecionada = dialog.SelectedPath;
                _comboPastaLocal.Text = _pastaEquipeSelecionada;
                _lblStatusDeteccao!.Text = "Pasta selecionada manualmente.";
            }
        };

        var btnDetectar = new Button
        {
            Text = "Detectar novamente",
            Location = new Point(162, 200),
            Width = 148,
            Height = 32
        };
        btnDetectar.Click += (_, _) => PreencherPastasDetectadas();

        _lblStatusDeteccao = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(540, 0),
            ForeColor = Color.FromArgb(71, 85, 105),
            Location = new Point(32, 246)
        };

        var lnkDepois = new LinkLabel
        {
            Text = "Configurar depois (usar apenas neste computador)",
            AutoSize = true,
            Location = new Point(32, 290)
        };
        lnkDepois.LinkClicked += (_, _) =>
        {
            _pastaEquipeSelecionada = string.Empty;
            _comboPastaLocal.Text = string.Empty;
            _etapaAtual = 3;
            RenderizarEtapa();
        };

        _conteudo.Controls.Add(lblPasta);
        _conteudo.Controls.Add(_comboPastaLocal);
        _conteudo.Controls.Add(btnProcurar);
        _conteudo.Controls.Add(btnDetectar);
        _conteudo.Controls.Add(_lblStatusDeteccao);
        _conteudo.Controls.Add(lnkDepois);

        PreencherPastasDetectadas();
    }

    private void MontarEtapaRevisao()
    {
        MontarCabecalho(
            "Etapa 4 de 6 · Revisão",
            "Revise a instalação",
            "Confira suas escolhas antes de começar. O Simnac será instalado apenas para o usuário atual do Windows.");

        string resumoPasta = string.IsNullOrWhiteSpace(_pastaEquipeSelecionada)
            ? "Uso individual (sem pasta da equipe configurada — pode ser ajustado depois em Configurações)"
            : _pastaEquipeSelecionada;

        AdicionarCardInfo(142, "Simnac — Simples Nacional e IBS/CBS", $"Instalação: usuário atual do Windows\nPasta da equipe:\n{resumoPasta}", altura: 112);

        var lblNota = new Label
        {
            Text = "A instalação começará somente quando você clicar em Instalar.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(32, 274)
        };
        _conteudo.Controls.Add(lblNota);
    }

    private void MontarEtapaInstalando()
    {
        MontarCabecalho(
            "Etapa 5 de 6 · Instalando",
            "Instalando o Simnac",
            "Aguarde enquanto preparamos o aplicativo. A tela de conclusão aparecerá ao final da instalação.");

        _lblStatusInstalacao = new Label
        {
            Text = "Instalando os arquivos e preparando a configuração...",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f),
            Location = new Point(32, 152)
        };

        _barraProgresso = new ProgressBar
        {
            Location = new Point(32, 186),
            Width = 540,
            Height = 20,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30
        };

        var lblNota = new Label
        {
            Text = "A instalação está em andamento. O percentual não está disponível nesta etapa.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(100, 116, 139),
            AutoSize = true,
            Location = new Point(32, 218)
        };

        _conteudo.Controls.Add(_lblStatusInstalacao);
        _conteudo.Controls.Add(_barraProgresso);
        _conteudo.Controls.Add(lblNota);
    }

    private void MontarEtapaConclusao()
    {
        MontarCabecalho(
            "Etapa 6 de 6 · Tudo pronto",
            "Tudo pronto!",
            "A instalação foi concluída. O Simnac está pronto para abrir quando você quiser.");

        AdicionarCardInfo(
            142,
            "✓ Simnac pronto para abrir",
            "Clique em \"Abrir Simnac\" para iniciar o aplicativo ou em \"Fechar\" para abri-lo depois.",
            altura: 78);
    }

    private void AdicionarCardInfo(int top, string titulo, string texto, int altura = 62)
    {
        var card = new Panel
        {
            Location = new Point(32, top),
            Width = 540,
            Height = altura,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(12)
        };

        var lblT = new Label
        {
            Text = titulo,
            Font = new Font("Segoe UI", 9.25f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            AutoSize = true,
            Location = new Point(12, 10)
        };
        var lblD = new Label
        {
            Text = texto,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(71, 85, 105),
            MaximumSize = new Size(510, 0),
            AutoSize = true,
            Location = new Point(12, 30)
        };

        card.Controls.Add(lblT);
        card.Controls.Add(lblD);
        _conteudo.Controls.Add(card);
    }

    private void AtualizarBotoesRodape()
    {
        _btnVoltar.Visible = _etapaAtual is > 0 and < 4;
        _btnCancelar.Visible = _etapaAtual < 5;
        _btnCancelar.Enabled = !_instalando;

        if (_etapaAtual == 3)
        {
            _btnAvancar.Text = "Instalar →";
            _btnAvancar.Visible = true;
            _btnAvancar.Enabled = true;
        }
        else if (_etapaAtual == 4)
        {
            _btnAvancar.Visible = false;
        }
        else if (_etapaAtual == 5)
        {
            _btnCancelar.Text = "Fechar";
            _btnCancelar.Visible = true;
            _btnCancelar.Enabled = true;
            _btnAvancar.Text = "Abrir Simnac →";
            _btnAvancar.Visible = true;
            _btnAvancar.Enabled = true;
        }
        else
        {
            _btnAvancar.Text = "Avançar →";
            _btnAvancar.Visible = true;
            _btnAvancar.Enabled = true;
        }
    }

    private async Task AvancarAsync()
    {
        if (_etapaAtual == 2 && _comboPastaLocal is not null)
        {
            _pastaEquipeSelecionada = _comboPastaLocal.Text.Trim();
        }

        if (_etapaAtual == 3)
        {
            _etapaAtual = 4;
            RenderizarEtapa();
            await ExecutarInstalacaoAsync();
            return;
        }

        if (_etapaAtual == 5)
        {
            string? exe = ExecutavelInstalado.Localizar();
            if (!string.IsNullOrWhiteSpace(exe))
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }

            Close();
            return;
        }

        _etapaAtual++;
        RenderizarEtapa();
    }

    private async Task ExecutarInstalacaoAsync()
    {
        _instalando = true;
        AtualizarBotoesRodape();

        try
        {
            await Task.Run(() =>
            {
                ExecutarSetupVelopackIncorporado();
                ConfiguracaoInstalacaoService.AplicarConfiguracaoInicial(_pastaEquipeSelecionada);
            });

            _instalacaoConcluida = true;
            _etapaAtual = 5;
            RenderizarEtapa();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Não foi possível concluir a instalação:\n{ex.Message}",
                "Erro na instalação",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            _etapaAtual = 3;
            RenderizarEtapa();
        }
        finally
        {
            _instalando = false;
            AtualizarBotoesRodape();
        }
    }

    private static void ExecutarSetupVelopackIncorporado()
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        using Stream? stream = asm.GetManifestResourceStream(RecursoSetupVelopack);
        if (stream is null)
        {
            // Em modo de desenvolvimento sem payload embutido, apenas aplica a configuração inicial.
            return;
        }

        string tempExe = Path.Combine(Path.GetTempPath(), $"Simnac-Setup-{Guid.NewGuid():N}.exe");
        try
        {
            using (var fs = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.CopyTo(fs);
            }

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = tempExe,
                Arguments = "--silent",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            proc?.WaitForExit();
            if (proc is not null && proc.ExitCode != 0)
            {
                throw new InvalidOperationException($"O instalador Velopack retornou código {proc.ExitCode}.");
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempExe))
                {
                    File.Delete(tempExe);
                }
            }
            catch
            {
                // Ignora falha ao remover temporário.
            }
        }
    }

    private void PreencherPastasDetectadas()
    {
        if (_comboPastaLocal is null || _lblStatusDeteccao is null)
        {
            return;
        }

        List<string> candidatas = DescobrirPastasOneDriveLocais();
        _comboPastaLocal.Items.Clear();
        foreach (string c in candidatas)
        {
            _comboPastaLocal.Items.Add(c);
        }

        if (candidatas.Count == 1 && string.IsNullOrWhiteSpace(_pastaEquipeSelecionada))
        {
            _pastaEquipeSelecionada = candidatas[0];
            _comboPastaLocal.Text = _pastaEquipeSelecionada;
            _lblStatusDeteccao.Text = "Uma pasta sincronizada foi encontrada. Confira o caminho.";
        }
        else if (candidatas.Count > 1)
        {
            _lblStatusDeteccao.Text = $"Foram encontradas {candidatas.Count} pastas candidatas. Selecione a pasta correta na lista acima.";
        }
        else
        {
            _lblStatusDeteccao.Text = "Nenhuma pasta sincronizada foi detectada automaticamente. Use 'Procurar pasta' ou configure depois.";
        }
    }

    private static List<string> DescobrirPastasOneDriveLocais()
    {
        var raizes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string varNome in new[] { "OneDriveCommercial", "OneDrive", "OneDriveConsumer" })
        {
            string? val = Environment.GetEnvironmentVariable(varNome);
            if (!string.IsNullOrWhiteSpace(val) && Directory.Exists(val))
            {
                raizes.Add(val);
            }
        }

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
            if (key is not null)
            {
                foreach (string sub in key.GetSubKeyNames())
                {
                    using RegistryKey? subKey = key.OpenSubKey(sub);
                    string? folder = subKey?.GetValue("UserFolder") as string;
                    if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                    {
                        raizes.Add(folder);
                    }
                }
            }
        }
        catch
        {
            // Ignora se o registro não estiver acessível.
        }

        var encontradas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raiz in raizes)
        {
            ProcurarEstrutura(raiz, 0, 3, encontradas);
        }

        return encontradas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void ProcurarEstrutura(string dir, int nivel, int maxNivel, HashSet<string> encontradas)
    {
        int subpastas = new[]
        {
            TeamSyncService.PastaBaseMensal,
            TeamSyncService.PastaConsultas,
            TeamSyncService.PastaConsolidado,
            TeamSyncService.PastaAtualizacoes
        }.Count(s => Directory.Exists(Path.Combine(dir, s)));

        if (subpastas >= 2)
        {
            encontradas.Add(Path.GetFullPath(dir));
            return;
        }

        if (nivel >= maxNivel)
        {
            return;
        }

        try
        {
            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                ProcurarEstrutura(sub, nivel + 1, maxNivel, encontradas);
            }
        }
        catch
        {
            // Ignora pastas inacessíveis.
        }
    }

    private static string? ObterUrlSharePointConfigurada()
    {
        string? envUrl = Environment.GetEnvironmentVariable("SIMNAC_SHAREPOINT_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return envUrl.Trim();
        }

        string arquivoUrl = Path.Combine(AppContext.BaseDirectory, "sharepoint-url.txt");
        if (File.Exists(arquivoUrl))
        {
            string texto = File.ReadAllText(arquivoUrl).Trim();
            if (!string.IsNullOrWhiteSpace(texto))
            {
                return texto;
            }
        }

        return null;
    }
}
