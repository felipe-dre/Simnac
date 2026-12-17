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
    private const int LarguraColunaConteudo = 520;
    private const int EspacamentoPadrao = 14;

    // Paleta oficial Dow Visual Identity Basics
    private static readonly Color CorDowRed = Color.FromArgb(232, 0, 51);
    private static readonly Color CorDowRedHover = Color.FromArgb(201, 0, 44);
    private static readonly Color CorDowRedPressed = Color.FromArgb(168, 0, 37);
    private static readonly Color CorDowBlue = Color.FromArgb(19, 81, 147);
    private static readonly Color CorDowSlate = Color.FromArgb(91, 103, 112);
    private static readonly Color CorTextoPrincipal = Color.FromArgb(15, 23, 42);
    private static readonly Color CorTextoSecundario = Color.FromArgb(71, 85, 105);
    private static readonly Color CorSuperficieCard = Color.FromArgb(245, 247, 250);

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
    private readonly Panel _cabecalho;
    private readonly Panel _areaCorpo;
    private readonly Button _btnCancelar;
    private readonly Button _btnVoltar;
    private readonly Button _btnAvancar;

    private Panel? _blocoCentralAtual;
    private ComboBox? _comboPastaLocal;
    private Label? _lblStatusDeteccao;
    private ProgressBar? _barraProgresso;
    private Label? _lblStatusInstalacao;

    public AssistenteInstalacao()
    {
        Text = "Instalar Simnac";
        ClientSize = new Size(880, 580);
        MinimumSize = new Size(840, 560);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        _sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 236,
            BackColor = Color.FromArgb(243, 245, 248),
            Padding = new Padding(20, 24, 16, 20)
        };

        var painelDireito = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White
        };

        // Cabeçalho sempre fixo no topo (etapa, título e subtítulo)
        _cabecalho = new Panel
        {
            Dock = DockStyle.Top,
            Height = 122,
            BackColor = Color.White,
            Padding = new Padding(36, 24, 36, 8)
        };

        var rodape = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 68,
            BackColor = Color.FromArgb(248, 249, 251),
            Padding = new Padding(36, 14, 36, 14)
        };

        _btnCancelar = new Button
        {
            Text = "Cancelar",
            Width = 100,
            Height = 36,
            Location = new Point(36, 16),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = CorTextoPrincipal
        };
        _btnCancelar.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        _btnCancelar.FlatAppearance.BorderSize = 1;
        _btnCancelar.Click += (_, _) =>
        {
            if (!_instalando)
            {
                Close();
            }
        };

        _btnAvancar = new Button
        {
            Text = "Avançar",
            Width = 124,
            Height = 36,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            BackColor = CorDowRed,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat
        };
        _btnAvancar.FlatAppearance.BorderSize = 0;
        _btnAvancar.FlatAppearance.MouseOverBackColor = CorDowRedHover;
        _btnAvancar.FlatAppearance.MouseDownBackColor = CorDowRedPressed;
        _btnAvancar.Location = new Point(rodape.Width - _btnAvancar.Width - 36, 16);
        _btnAvancar.Click += async (_, _) => await AvancarAsync();

        _btnVoltar = new Button
        {
            Text = "Voltar",
            Width = 100,
            Height = 36,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = CorTextoPrincipal
        };
        _btnVoltar.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        _btnVoltar.FlatAppearance.BorderSize = 1;
        _btnVoltar.Location = new Point(_btnAvancar.Left - _btnVoltar.Width - 10, 16);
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

        // Área central que centraliza vertical e horizontalmente o conteúdo de cada etapa
        _areaCorpo = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            AutoScroll = true
        };
        _areaCorpo.Resize += (_, _) => CentralizarBlocoConteudo();

        painelDireito.Controls.Add(_areaCorpo);
        painelDireito.Controls.Add(_cabecalho);
        painelDireito.Controls.Add(rodape);

        Controls.Add(painelDireito);
        Controls.Add(_sidebar);

        RenderizarEtapa();
    }

    private void RenderizarEtapa()
    {
        RenderizarSidebar();
        _cabecalho.Controls.Clear();
        _areaCorpo.Controls.Clear();
        _blocoCentralAtual = null;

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

        CentralizarBlocoConteudo();
        AtualizarBotoesRodape();
    }

    private void RenderizarSidebar()
    {
        _sidebar.Controls.Clear();

        var lblApp = new Label
        {
            Text = "Simnac",
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = CorTextoPrincipal,
            AutoSize = true,
            Location = new Point(20, 22)
        };
        var lblSub = new Label
        {
            Text = "Simples Nacional · IBS/CBS",
            Font = new Font("Segoe UI", 8.25f),
            ForeColor = CorDowSlate,
            AutoSize = true,
            Location = new Point(20, 48)
        };
        var lblSecao = new Label
        {
            Text = "CONFIGURAÇÃO INICIAL",
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = CorDowSlate,
            AutoSize = true,
            Location = new Point(20, 82)
        };

        _sidebar.Controls.Add(lblApp);
        _sidebar.Controls.Add(lblSub);
        _sidebar.Controls.Add(lblSecao);

        int y = 112;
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
                Location = new Point(20, y + 3),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                BackColor = concluida
                    ? CorDowRed
                    : ativa ? CorDowBlue : Color.FromArgb(224, 229, 234),
                ForeColor = concluida || ativa
                    ? Color.White
                    : CorDowSlate
            };

            var lblTitulo = new Label
            {
                Text = Etapas[i].Titulo,
                Font = new Font("Segoe UI", 9.25f, ativa ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = ativa ? CorTextoPrincipal : CorTextoSecundario,
                AutoSize = true,
                Location = new Point(54, y)
            };

            var lblDesc = new Label
            {
                Text = Etapas[i].Subtitulo,
                Font = new Font("Segoe UI", 8f),
                ForeColor = CorDowSlate,
                AutoSize = true,
                Location = new Point(54, y + 18)
            };

            _sidebar.Controls.Add(badge);
            _sidebar.Controls.Add(lblTitulo);
            _sidebar.Controls.Add(lblDesc);
            y += 52;
        }

        var lblRodape1 = new Label
        {
            Text = "Instalação para este usuário",
            Font = new Font("Segoe UI", 8f),
            ForeColor = CorDowSlate,
            AutoSize = true,
            Location = new Point(20, _sidebar.Height - 54),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        var lblRodape2 = new Label
        {
            Text = "Simnac 1.1.0 · Desenvolvido por DM&T",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = CorDowSlate,
            AutoSize = true,
            Location = new Point(20, _sidebar.Height - 34),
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
            ForeColor = CorDowBlue,
            AutoSize = true,
            Location = new Point(36, 20)
        };
        var lblTitulo = new Label
        {
            Text = titulo,
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = CorTextoPrincipal,
            AutoSize = true,
            Location = new Point(36, 40)
        };
        var lblDesc = new Label
        {
            Text = descricao,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = CorTextoSecundario,
            MaximumSize = new Size(560, 0),
            AutoSize = true,
            Location = new Point(36, 78)
        };

        _cabecalho.Controls.Add(lblEtapa);
        _cabecalho.Controls.Add(lblTitulo);
        _cabecalho.Controls.Add(lblDesc);
        _cabecalho.Height = Math.Max(118, lblDesc.Bottom + 12);
    }

    private Panel CriarBlocoCentral()
    {
        var bloco = new Panel
        {
            Width = LarguraColunaConteudo,
            BackColor = Color.White
        };
        _blocoCentralAtual = bloco;
        _areaCorpo.Controls.Add(bloco);
        return bloco;
    }

    private void CentralizarBlocoConteudo()
    {
        if (_blocoCentralAtual is null)
        {
            return;
        }

        int x = Math.Max(24, (_areaCorpo.ClientSize.Width - _blocoCentralAtual.Width) / 2);
        int y = Math.Max(12, (_areaCorpo.ClientSize.Height - _blocoCentralAtual.Height) / 2);
        _blocoCentralAtual.Location = new Point(x, y);
    }

    private void MontarEtapaBoasVindas()
    {
        MontarCabecalho(
            "Etapa 1 de 6 · Boas-vindas",
            "Bem-vindo ao Simnac",
            "Mais clareza para sua rotina fiscal. Consulte o Simples Nacional e o Regime Regular de IBS/CBS em um só lugar.");

        Panel bloco = CriarBlocoCentral();
        int y = 0;

        y = AdicionarCardInfo(bloco, y, "Da planilha à resposta", "Importe CNPJs e cruze os dados com a base mensal da Receita Federal.", CorDowBlue);
        y = AdicionarCardInfo(bloco, y, "Menos consultas, mais agilidade", "Reaproveite resultados recentes e consulte o portal somente quando necessário.", CorDowRed);
        y = AdicionarCardInfo(bloco, y, "Resultados que sua equipe compartilha", "Exporte as consultas e organize os arquivos em uma pasta compartilhada.", CorDowBlue);

        var lblNota = new Label
        {
            Text = "Seus arquivos permanecem no seu computador.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = CorDowSlate,
            TextAlign = ContentAlignment.MiddleCenter,
            Width = LarguraColunaConteudo,
            Height = 24,
            Location = new Point(0, y + 4)
        };
        bloco.Controls.Add(lblNota);
        bloco.Height = lblNota.Bottom + 4;
    }

    private void MontarEtapaPastaEquipe()
    {
        MontarCabecalho(
            "Etapa 2 de 6 · Pasta da equipe",
            "Conecte sua equipe",
            "Sincronize a pasta compartilhada para manter as informações disponíveis para toda a equipe.");

        Panel bloco = CriarBlocoCentral();
        int y = 0;

        y = AdicionarCardInfo(bloco, y, "1. Abra a pasta compartilhada", "Acesse a pasta do Simnac no SharePoint pelo navegador.", CorDowBlue);

        string? urlSharePoint = ObterUrlSharePointConfigurada();
        if (!string.IsNullOrWhiteSpace(urlSharePoint))
        {
            var lnk = new LinkLabel
            {
                Text = "Abrir pasta no SharePoint",
                LinkColor = CorDowBlue,
                ActiveLinkColor = CorDowRed,
                AutoSize = true,
                Location = new Point(16, y - 4)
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
            bloco.Controls.Add(lnk);
            y = lnk.Bottom + EspacamentoPadrao;
        }

        y = AdicionarCardInfo(bloco, y, "2. Adicione ao seu OneDrive", "Selecione \"Add shortcut to OneDrive\" e escolha \"My files\" / \"My Drive\".", CorDowBlue);
        y = AdicionarCardInfo(bloco, y, "3. Aguarde a sincronização", "Confira se a pasta aparece no Explorador de Arquivos e avance para selecioná-la.", CorDowBlue);

        var lblDica = new Label
        {
            Text = "Não quer conectar agora? Avance e configure a pasta depois em Configurações.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = CorTextoSecundario,
            TextAlign = ContentAlignment.MiddleCenter,
            Width = LarguraColunaConteudo,
            Height = 24,
            Location = new Point(0, y + 4)
        };
        bloco.Controls.Add(lblDica);
        bloco.Height = lblDica.Bottom + 4;
    }

    private void MontarEtapaLocalizacao()
    {
        MontarCabecalho(
            "Etapa 3 de 6 · Localização",
            "Encontre a pasta local",
            "Informe o caminho da pasta sincronizada no seu computador. Você também pode configurar isso depois.");

        Panel bloco = CriarBlocoCentral();
        int y = 0;

        var lblPasta = new Label
        {
            Text = "Pasta da equipe (opcional)",
            Font = new Font("Segoe UI", 9.25f, FontStyle.Bold),
            ForeColor = CorTextoPrincipal,
            AutoSize = true,
            Location = new Point(0, y)
        };
        bloco.Controls.Add(lblPasta);
        y = lblPasta.Bottom + 8;

        _comboPastaLocal = new ComboBox
        {
            Location = new Point(0, y),
            Width = LarguraColunaConteudo,
            DropDownStyle = ComboBoxStyle.DropDown,
            Text = _pastaEquipeSelecionada
        };
        bloco.Controls.Add(_comboPastaLocal);
        y = _comboPastaLocal.Bottom + EspacamentoPadrao;

        var btnProcurar = new Button
        {
            Text = "Procurar pasta",
            Location = new Point(0, y),
            Width = 136,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = CorSuperficieCard,
            ForeColor = CorTextoPrincipal
        };
        btnProcurar.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        btnProcurar.FlatAppearance.BorderSize = 1;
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
            Location = new Point(btnProcurar.Right + 10, y),
            Width = 156,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = CorSuperficieCard,
            ForeColor = CorTextoPrincipal
        };
        btnDetectar.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        btnDetectar.FlatAppearance.BorderSize = 1;
        btnDetectar.Click += (_, _) => PreencherPastasDetectadas();

        bloco.Controls.Add(btnProcurar);
        bloco.Controls.Add(btnDetectar);
        y = btnProcurar.Bottom + EspacamentoPadrao;

        _lblStatusDeteccao = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(LarguraColunaConteudo, 0),
            ForeColor = CorTextoSecundario,
            Location = new Point(0, y)
        };
        bloco.Controls.Add(_lblStatusDeteccao);

        PreencherPastasDetectadas();
        y = Math.Max(y + 24, _lblStatusDeteccao.Bottom + EspacamentoPadrao);

        var lnkDepois = new LinkLabel
        {
            Text = "Configurar depois (usar apenas neste computador)",
            LinkColor = CorDowBlue,
            ActiveLinkColor = CorDowRed,
            AutoSize = true,
            Location = new Point(0, y)
        };
        lnkDepois.LinkClicked += (_, _) =>
        {
            _pastaEquipeSelecionada = string.Empty;
            _comboPastaLocal.Text = string.Empty;
            _etapaAtual = 3;
            RenderizarEtapa();
        };
        bloco.Controls.Add(lnkDepois);
        bloco.Height = lnkDepois.Bottom + 8;
    }

    private void MontarEtapaRevisao()
    {
        MontarCabecalho(
            "Etapa 4 de 6 · Revisão",
            "Revise a instalação",
            "Confira suas escolhas antes de começar. O Simnac será instalado apenas para o usuário atual do Windows.");

        Panel bloco = CriarBlocoCentral();
        int y = 0;

        string resumoPasta = string.IsNullOrWhiteSpace(_pastaEquipeSelecionada)
            ? "Uso individual (sem pasta da equipe configurada — pode ser ajustado depois em Configurações)"
            : _pastaEquipeSelecionada;

        y = AdicionarCardInfo(
            bloco,
            y,
            "Simnac — Simples Nacional e IBS/CBS",
            $"Instalação: usuário atual do Windows\r\nPasta da equipe:\r\n{resumoPasta}",
            CorDowBlue);

        var lblNota = new Label
        {
            Text = "A instalação começará somente quando você clicar em Instalar.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = CorDowSlate,
            TextAlign = ContentAlignment.MiddleCenter,
            Width = LarguraColunaConteudo,
            Height = 24,
            Location = new Point(0, y + 4)
        };
        bloco.Controls.Add(lblNota);
        bloco.Height = lblNota.Bottom + 4;
    }

    private void MontarEtapaInstalando()
    {
        MontarCabecalho(
            "Etapa 5 de 6 · Instalando",
            "Instalando o Simnac",
            "Aguarde enquanto preparamos o aplicativo. A tela de conclusão aparecerá ao final da instalação.");

        Panel bloco = CriarBlocoCentral();
        int y = 0;

        _lblStatusInstalacao = new Label
        {
            Text = "Instalando os arquivos e preparando a configuração...",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = CorTextoPrincipal,
            TextAlign = ContentAlignment.MiddleCenter,
            Width = LarguraColunaConteudo,
            Height = 26,
            Location = new Point(0, y)
        };
        bloco.Controls.Add(_lblStatusInstalacao);
        y = _lblStatusInstalacao.Bottom + EspacamentoPadrao;

        _barraProgresso = new ProgressBar
        {
            Location = new Point(0, y),
            Width = LarguraColunaConteudo,
            Height = 18,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30
        };
        bloco.Controls.Add(_barraProgresso);
        y = _barraProgresso.Bottom + EspacamentoPadrao;

        var lblNota = new Label
        {
            Text = "Aguarde alguns instantes enquanto finalizamos a instalação.",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = CorDowSlate,
            TextAlign = ContentAlignment.MiddleCenter,
            Width = LarguraColunaConteudo,
            Height = 24,
            Location = new Point(0, y)
        };
        bloco.Controls.Add(lblNota);
        bloco.Height = lblNota.Bottom + 4;
    }

    private void MontarEtapaConclusao()
    {
        MontarCabecalho(
            "Etapa 6 de 6 · Tudo pronto",
            "Tudo pronto!",
            "A instalação foi concluída. O Simnac está pronto para abrir quando você quiser.");

        Panel bloco = CriarBlocoCentral();
        int y = AdicionarCardInfo(
            bloco,
            0,
            "✓ Simnac pronto para abrir",
            "Clique em \"Abrir Simnac\" para iniciar o aplicativo ou em \"Fechar\" para abri-lo depois.",
            CorDowRed);

        bloco.Height = y;
    }

    /// <summary>
    /// Cria um cartão sem bordas pretas, com altura calculada dinamicamente para nunca cortar texto.
    /// </summary>
    private static int AdicionarCardInfo(Panel container, int top, string titulo, string texto, Color corDestaque)
    {
        const int paddingHorizontal = 18;
        const int paddingVertical = 14;
        int larguraTexto = LarguraColunaConteudo - (paddingHorizontal * 2) - 4;

        var card = new Panel
        {
            Location = new Point(0, top),
            Width = LarguraColunaConteudo,
            BackColor = CorSuperficieCard,
            BorderStyle = BorderStyle.None
        };

        var faixaLateral = new Panel
        {
            Dock = DockStyle.Left,
            Width = 4,
            BackColor = corDestaque
        };

        var lblT = new Label
        {
            Text = titulo,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = CorTextoPrincipal,
            AutoSize = true,
            MaximumSize = new Size(larguraTexto, 0),
            UseMnemonic = false,
            Location = new Point(paddingHorizontal + 4, paddingVertical)
        };

        var lblD = new Label
        {
            Text = texto,
            Font = new Font("Segoe UI", 9f),
            ForeColor = CorTextoSecundario,
            AutoSize = true,
            MaximumSize = new Size(larguraTexto, 0),
            UseMnemonic = false,
            Location = new Point(paddingHorizontal + 4, paddingVertical + lblT.PreferredHeight + 6)
        };

        int alturaCalculada = paddingVertical + lblT.PreferredHeight + 6 + lblD.PreferredHeight + paddingVertical;
        card.Height = Math.Max(68, alturaCalculada);

        card.Controls.Add(lblT);
        card.Controls.Add(lblD);
        card.Controls.Add(faixaLateral);
        container.Controls.Add(card);

        return card.Bottom + EspacamentoPadrao;
    }

    private void AtualizarBotoesRodape()
    {
        _btnVoltar.Visible = _etapaAtual is > 0 and < 4;
        _btnCancelar.Visible = _etapaAtual < 5;
        _btnCancelar.Enabled = !_instalando;

        if (_etapaAtual == 3)
        {
            _btnAvancar.Text = "Instalar";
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
            _btnAvancar.Text = "Abrir Simnac";
            _btnAvancar.Visible = true;
            _btnAvancar.Enabled = true;
        }
        else
        {
            _btnAvancar.Text = "Avançar";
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
            if (string.IsNullOrWhiteSpace(_pastaEquipeSelecionada))
            {
                _pastaEquipeSelecionada = candidatas[0];
                _comboPastaLocal.Text = _pastaEquipeSelecionada;
            }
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

        foreach (string varNome in new[] { "SIMNAC_ONEDRIVE_ROOT", "OneDriveCommercial", "OneDrive", "OneDriveConsumer" })
        {
            string? val = Environment.GetEnvironmentVariable(varNome);
            if (!string.IsNullOrWhiteSpace(val) && Directory.Exists(val))
            {
                raizes.Add(val);
            }
        }

        // Também varre pastas OneDrive* no perfil do usuário atual (ex.: "OneDrive - The Dow Chemical Company")
        try
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile) && Directory.Exists(userProfile))
            {
                foreach (string dir in Directory.EnumerateDirectories(userProfile, "OneDrive*"))
                {
                    raizes.Add(dir);
                }
            }
        }
        catch
        {
            // Ignora pastas inacessíveis.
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
            // Profundidade 4 cobre todos os formatos reais do SharePoint/OneDrive corporativo:
            // - OneDrive - The Dow Chemical Company\LAA Tax File Share - Simnac - Simples Nacional
            // - OneDrive - The Dow Chemical Company\LAA Tax File Share - Tax_IT\Simnac - Simples Nacional
            // - OneDrive - The Dow Chemical Company\LAA Tax File Share - LAA_TAX_Public_Share\Tax_IT\Simnac - Simples Nacional
            ProcurarEstrutura(raiz, 0, 4, encontradas);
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

        string nomePasta = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        bool nomeSimnacCorporativo =
            nomePasta.Contains("Simnac", StringComparison.OrdinalIgnoreCase) &&
            nomePasta.Contains("Simples Nacional", StringComparison.OrdinalIgnoreCase);

        if (subpastas >= 2 || nomeSimnacCorporativo)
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
