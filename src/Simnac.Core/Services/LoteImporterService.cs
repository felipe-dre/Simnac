using ClosedXML.Excel;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Importador de lotes de CNPJs a partir de CSV, TXT ou planilhas Excel (.xlsx).
/// Preserva zeros à esquerda mesmo quando planilhas do Excel armazenam o CNPJ como número.
/// </summary>
public sealed class LoteImporterService : ILoteImporter
{
    public async Task<ResultadoImportacaoLote> ImportarAsync(
        string caminhoArquivo,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(caminhoArquivo) || !File.Exists(caminhoArquivo))
        {
            throw new FileNotFoundException("Arquivo de lote não encontrado.", caminhoArquivo);
        }

        string extensao = Path.GetExtension(caminhoArquivo).ToLowerInvariant();
        if (extensao == ".xlsx")
        {
            return await Task.Run(() => ImportarExcel(caminhoArquivo, cancellationToken), cancellationToken);
        }

        return await ImportarTextoDelimitadoAsync(caminhoArquivo, cancellationToken);
    }

    private static async Task<ResultadoImportacaoLote> ImportarTextoDelimitadoAsync(
        string caminhoArquivo,
        CancellationToken cancellationToken)
    {
        string[] linhas = await File.ReadAllLinesAsync(caminhoArquivo, cancellationToken);
        var validas = new List<EmpresaEntrada>();
        var invalidas = new List<LinhaInvalidaImportacao>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        int duplicados = 0;
        int totalLidas = 0;

        int indiceCnpj = 0;
        int indiceRazao = -1;
        char delimitador = ';';
        bool cabecalhoAnalisado = false;

        for (int i = 0; i < linhas.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string linha = linhas[i].Trim();
            if (string.IsNullOrWhiteSpace(linha))
            {
                continue;
            }

            if (!cabecalhoAnalisado)
            {
                delimitador = DetectarDelimitador(linha);
                string[] colunasPrimeiraLinha = QuebrarLinhaCsv(linha, delimitador);
                cabecalhoAnalisado = true;

                if (PareceCabecalho(colunasPrimeiraLinha, out int colCnpj, out int colRazao))
                {
                    indiceCnpj = colCnpj;
                    indiceRazao = colRazao;
                    continue;
                }

                if (colunasPrimeiraLinha.Length > 1)
                {
                    indiceRazao = 1;
                }
            }

            totalLidas++;
            string[] colunas = QuebrarLinhaCsv(linha, delimitador);
            string bruto = indiceCnpj < colunas.Length ? colunas[indiceCnpj] : linha;
            string? razao = indiceRazao >= 0 && indiceRazao < colunas.Length
                ? LimparTextoOpcional(colunas[indiceRazao])
                : null;

            ProcessarRegistro(
                numeroLinha: i + 1,
                valorBruto: bruto,
                razaoSocial: razao,
                celulaNumericaExcel: false,
                vistos: vistos,
                validas: validas,
                invalidas: invalidas,
                duplicados: ref duplicados);
        }

        return new ResultadoImportacaoLote(caminhoArquivo, validas, totalLidas, duplicados, invalidas);
    }

    private static ResultadoImportacaoLote ImportarExcel(string caminhoArquivo, CancellationToken cancellationToken)
    {
        var validas = new List<EmpresaEntrada>();
        var invalidas = new List<LinhaInvalidaImportacao>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        int duplicados = 0;
        int totalLidas = 0;

        using var workbook = new XLWorkbook(caminhoArquivo);
        IXLWorksheet planilha = workbook.Worksheets.First();
        IXLRange? faixa = planilha.RangeUsed();
        if (faixa is null)
        {
            return new ResultadoImportacaoLote(caminhoArquivo, validas, 0, 0, invalidas);
        }

        int primeiraLinha = faixa.FirstRow().RowNumber();
        int ultimaLinha = faixa.LastRow().RowNumber();
        int primeiraColuna = faixa.FirstColumn().ColumnNumber();
        int ultimaColuna = faixa.LastColumn().ColumnNumber();

        int colCnpj = primeiraColuna;
        int colRazao = ultimaColuna > primeiraColuna ? primeiraColuna + 1 : -1;
        int linhaInicialDados = primeiraLinha;

        string[] cabecalhoCandidato = Enumerable.Range(primeiraColuna, ultimaColuna - primeiraColuna + 1)
            .Select(c => planilha.Cell(primeiraLinha, c).GetFormattedString().Trim())
            .ToArray();

        if (PareceCabecalho(cabecalhoCandidato, out int offsetCnpj, out int offsetRazao))
        {
            colCnpj = primeiraColuna + offsetCnpj;
            colRazao = offsetRazao >= 0 ? primeiraColuna + offsetRazao : -1;
            linhaInicialDados = primeiraLinha + 1;
        }

        for (int row = linhaInicialDados; row <= ultimaLinha; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IXLCell celulaCnpj = planilha.Cell(row, colCnpj);
            if (celulaCnpj.IsEmpty())
            {
                continue;
            }

            totalLidas++;
            bool celulaNumerica = celulaCnpj.DataType == XLDataType.Number;
            string valorBruto = celulaCnpj.GetFormattedString();
            string? razao = colRazao > 0
                ? LimparTextoOpcional(planilha.Cell(row, colRazao).GetFormattedString())
                : null;

            ProcessarRegistro(
                numeroLinha: row,
                valorBruto: valorBruto,
                razaoSocial: razao,
                celulaNumericaExcel: celulaNumerica,
                vistos: vistos,
                validas: validas,
                invalidas: invalidas,
                duplicados: ref duplicados);
        }

        return new ResultadoImportacaoLote(caminhoArquivo, validas, totalLidas, duplicados, invalidas);
    }

    private static void ProcessarRegistro(
        int numeroLinha,
        string valorBruto,
        string? razaoSocial,
        bool celulaNumericaExcel,
        HashSet<string> vistos,
        List<EmpresaEntrada> validas,
        List<LinhaInvalidaImportacao> invalidas,
        ref int duplicados)
    {
        string normalizado = CnpjNormalizer.Normalizar(valorBruto);

        // Planilhas Excel frequentemente removem zeros à esquerda quando o CNPJ é salvo como número.
        if (celulaNumericaExcel &&
            normalizado.Length > 0 &&
            normalizado.Length < CnpjNormalizer.TamanhoCnpjCompleto &&
            normalizado.All(char.IsDigit))
        {
            normalizado = normalizado.PadLeft(CnpjNormalizer.TamanhoCnpjCompleto, '0');
        }

        if (!CnpjNormalizer.PossuiFormatoValido(normalizado))
        {
            invalidas.Add(new LinhaInvalidaImportacao(
                numeroLinha,
                valorBruto,
                $"Formato inválido após normalização ({normalizado.Length} caracteres; esperado 14)."));
            return;
        }

        if (!vistos.Add(normalizado))
        {
            duplicados++;
            return;
        }

        validas.Add(new EmpresaEntrada(
            CnpjCompleto: normalizado,
            CnpjBasico: CnpjNormalizer.ExtrairCnpjBasico(normalizado),
            RazaoSocial: razaoSocial,
            LinhaOrigem: numeroLinha));
    }

    private static char DetectarDelimitador(string linha)
    {
        if (linha.Contains(';')) return ';';
        if (linha.Contains('\t')) return '\t';
        if (linha.Contains(',')) return ',';
        return ';';
    }

    private static bool PareceCabecalho(string[] colunas, out int colCnpj, out int colRazao)
    {
        colCnpj = 0;
        colRazao = -1;

        bool encontrouTitulo = false;
        for (int i = 0; i < colunas.Length; i++)
        {
            string nome = colunas[i].Trim().Trim('"').ToUpperInvariant();
            if (nome.Contains("CNPJ") || nome.Contains("INSCRICAO") || nome.Contains("DOCUMENTO"))
            {
                colCnpj = i;
                encontrouTitulo = true;
            }
            else if (nome.Contains("RAZAO") || nome.Contains("RAZÃO") || nome.Contains("NOME") || nome.Contains("EMPRESA"))
            {
                colRazao = i;
                encontrouTitulo = true;
            }
        }

        return encontrouTitulo;
    }

    private static string[] QuebrarLinhaCsv(string linha, char delimitador)
    {
        var campos = new List<string>();
        bool entreAspas = false;
        int inicio = 0;

        for (int i = 0; i < linha.Length; i++)
        {
            char c = linha[i];
            if (c == '"')
            {
                entreAspas = !entreAspas;
            }
            else if (c == delimitador && !entreAspas)
            {
                campos.Add(linha[inicio..i].Trim().Trim('"'));
                inicio = i + 1;
            }
        }

        campos.Add(linha[inicio..].Trim().Trim('"'));
        return campos.ToArray();
    }

    private static string? LimparTextoOpcional(string? texto)
    {
        string? limpo = texto?.Trim().Trim('"');
        return string.IsNullOrWhiteSpace(limpo) ? null : limpo;
    }
}
