namespace Simnac.Core.Models;

/// <summary>
/// Enquadramento da empresa no Simples Nacional após triagem offline ou consulta no portal da Receita.
/// </summary>
public enum StatusSimplesNacional
{
    Desconhecido = 0,
    OptanteSimples = 1,
    NaoOptante = 2,
    Mei = 3,
    NaoEncontradoNaBaseOffline = 4
}

/// <summary>
/// Situação da empresa quanto à opção pelo Regime Regular de IBS/CBS (Reforma Tributária).
/// </summary>
public enum StatusRegimeIbsCbs
{
    NaoVerificado = 0,
    RegimeRegular = 1,
    RecolhimentoNoSimples = 2,
    NaoAplicavel = 3
}

/// <summary>
/// Origem do último dado consolidado no cache local SQLite.
/// </summary>
public enum OrigemResultado
{
    TriagemOffline = 1,
    PortalReceitaWebView = 2
}

/// <summary>
/// Estado operacional de um item na fila do motor de consulta.
/// </summary>
public enum StatusItemFila
{
    Pendente = 0,
    EmConsulta = 1,
    AguardandoCaptcha = 2,
    Concluido = 3,
    IgnoradoPeloCache = 4,
    DescartadoNaTriagem = 5,
    Erro = 6
}
