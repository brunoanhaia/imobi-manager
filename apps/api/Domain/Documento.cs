namespace ImobiManager.Api.Domain;

public class Documento
{
    public int Id { get; set; }
    public int PessoaId { get; set; }
    public Pessoa? Pessoa { get; set; }

    public DocumentoTipo Tipo { get; set; }
    public string NomeArquivoOriginal { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long TamanhoBytes { get; set; }

    public DocumentoStatus Status { get; set; } = DocumentoStatus.EmAnalise;
    public string? ObservacaoAnalise { get; set; }
    /// <summary>Validade do documento (ex.: comprovantes). Nulo = sem validade.</summary>
    public DateOnly? Validade { get; set; }

    public DateTime EnviadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? AnalisadoEm { get; set; }
    public int? AnalisadoPorId { get; set; }

    public List<DocumentoAcesso> Acessos { get; set; } = new();
}

/// <summary>Trilha de auditoria (LGPD): quem visualizou/baixou cada documento.</summary>
public class DocumentoAcesso
{
    public int Id { get; set; }
    public int DocumentoId { get; set; }
    public Documento? Documento { get; set; }
    public int UsuarioId { get; set; }
    public string UsuarioNome { get; set; } = string.Empty;
    public DocumentoAcaoAcesso Acao { get; set; } = DocumentoAcaoAcesso.Visualizacao;
    public DateTime AcessoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Regras de análise cadastral: documentos exigidos por papel.
/// Documentos pendentes/expirados BLOQUEIAM a geração do contrato
/// para locatários e fiadores (decisão de negócio validada com o cliente).
/// </summary>
public static class DocumentoRules
{
    /// <summary>
    /// Tipos exigidos para o papel. Identificação aceita RG **ou** CNH
    /// (tratados como grupo "identidade").
    /// </summary>
    public static List<DocumentoTipo> TiposExigidos(PapelPessoa papel)
    {
        // PapelPessoa é [Flags]: usar bitwise para papéis combinados (ex.: Locatario | Fiador).
        if ((papel & (PapelPessoa.Locatario | PapelPessoa.Fiador)) == 0) return new();

        return new()
        {
            DocumentoTipo.RG,
            DocumentoTipo.CNH, // grupo identidade: basta um dos dois
            DocumentoTipo.CPF,
            DocumentoTipo.ComprovanteResidencia,
            DocumentoTipo.ComprovanteRenda
        };
    }

    /// <summary>Documentos obrigatórios do papel que não possuem versão aprovada e válida na data de referência.</summary>
    public static List<DocumentoTipo> Pendencias(PapelPessoa papel, IReadOnlyList<Documento> documentos, DateOnly dataReferencia)
    {
        var exigidos = TiposExigidos(papel);
        if (exigidos.Count == 0) return new();

        bool Aprovado(DocumentoTipo tipo)
        {
            return documentos.Any(d =>
                d.Tipo == tipo &&
                d.Status == DocumentoStatus.Aprovado &&
                (d.Validade == null || d.Validade >= dataReferencia));
        }

        // Identidade: RG ou CNH — um dos dois basta.
        if (exigidos.Contains(DocumentoTipo.RG) &&
            (Aprovado(DocumentoTipo.RG) || Aprovado(DocumentoTipo.CNH)))
        {
            exigidos.RemoveAll(t => t == DocumentoTipo.RG || t == DocumentoTipo.CNH);
        }

        return exigidos.Where(t => !Aprovado(t)).ToList();
    }
}
