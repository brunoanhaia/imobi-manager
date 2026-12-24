using ImobiManager.Api.Domain;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class DocumentoRulesTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 3);

    private static Documento Doc(DocumentoTipo tipo, DocumentoStatus status = DocumentoStatus.Aprovado, DateOnly? validade = null) => new()
    {
        Tipo = tipo,
        Status = status,
        Validade = validade,
        EnviadoEm = DateTime.UtcNow,
    };

    [Fact]
    public void LocatarioSemDocumentos_TodosOsExigidosPendentes()
    {
        var pendencias = DocumentoRules.Pendencias(PapelPessoa.Locatario, new List<Documento>(), Hoje);

        // Grupo identidade: RG **ou** CNH entram juntos na pendência enquanto nenhum dos dois existe.
        Assert.Contains(DocumentoTipo.RG, pendencias);
        Assert.Contains(DocumentoTipo.CNH, pendencias);
        Assert.Contains(DocumentoTipo.CPF, pendencias);
        Assert.Contains(DocumentoTipo.ComprovanteResidencia, pendencias);
        Assert.Contains(DocumentoTipo.ComprovanteRenda, pendencias);
        Assert.Equal(5, pendencias.Count);
    }

    [Theory]
    [InlineData(DocumentoTipo.RG)]
    [InlineData(DocumentoTipo.CNH)]
    public void IdentidadeAprovada_GrupoRgCnhSaiDaPendencia(DocumentoTipo tipoIdentidade)
    {
        var docs = new List<Documento>
        {
            Doc(tipoIdentidade),
            Doc(DocumentoTipo.CPF),
            Doc(DocumentoTipo.ComprovanteResidencia),
            Doc(DocumentoTipo.ComprovanteRenda),
        };

        var pendencias = DocumentoRules.Pendencias(PapelPessoa.Fiador, docs, Hoje);

        Assert.Empty(pendencias);
    }

    [Fact]
    public void ComprovanteAprovadoMasExpirado_ContaComoPendente()
    {
        var docs = new List<Documento>
        {
            Doc(DocumentoTipo.RG),
            Doc(DocumentoTipo.CPF),
            Doc(DocumentoTipo.ComprovanteResidencia, validade: Hoje.AddDays(-1)),
            Doc(DocumentoTipo.ComprovanteRenda, validade: Hoje),
        };

        var pendencias = DocumentoRules.Pendencias(PapelPessoa.Locatario, docs, Hoje);

        Assert.Single(pendencias);
        Assert.Equal(DocumentoTipo.ComprovanteResidencia, pendencias[0]);
    }

    [Fact]
    public void DocumentoRejeitadoNaoSatisfazChecklist()
    {
        var docs = new List<Documento> { Doc(DocumentoTipo.CPF, DocumentoStatus.Rejeitado) };

        var pendencias = DocumentoRules.Pendencias(PapelPessoa.Locatario, docs, Hoje);

        Assert.Contains(DocumentoTipo.CPF, pendencias);
    }

    [Fact]
    public void PapeisSemExigencia_ProprietarioENaoGeraPendencia()
    {
        var pendencias = DocumentoRules.Pendencias(PapelPessoa.Proprietario, new List<Documento>(), Hoje);
        Assert.Empty(pendencias);

        pendencias = DocumentoRules.Pendencias(PapelPessoa.Corretor, new List<Documento>(), Hoje);
        Assert.Empty(pendencias);
    }

    [Fact]
    public void RequisitosDeFiadorELocatarioSaoIguais()
    {
        Assert.Equal(
            DocumentoRules.TiposExigidos(PapelPessoa.Locatario),
            DocumentoRules.TiposExigidos(PapelPessoa.Fiador));
    }

    [Theory]
    [InlineData(PapelPessoa.Locatario | PapelPessoa.Fiador)]
    [InlineData(PapelPessoa.Proprietario | PapelPessoa.Locatario)]
    [InlineData(PapelPessoa.Locatario | PapelPessoa.Corretor)]
    [InlineData(PapelPessoa.Proprietario | PapelPessoa.Fiador | PapelPessoa.Corretor)]
    public void CombinedRolesWithTenantOrGuarantor_RequireDocuments(PapelPessoa role)
    {
        var pending = DocumentoRules.Pendencias(role, new List<Documento>(), Hoje);

        Assert.Equal(5, pending.Count);
        Assert.Contains(DocumentoTipo.RG, pending);
        Assert.Contains(DocumentoTipo.CNH, pending);
        Assert.Contains(DocumentoTipo.CPF, pending);
        Assert.Contains(DocumentoTipo.ComprovanteResidencia, pending);
        Assert.Contains(DocumentoTipo.ComprovanteRenda, pending);
    }

    [Theory]
    [InlineData(PapelPessoa.Nenhum)]
    [InlineData(PapelPessoa.Proprietario | PapelPessoa.Corretor)]
    public void CombinedRolesWithoutTenantOrGuarantor_RequireNoDocuments(PapelPessoa role)
    {
        Assert.Empty(DocumentoRules.TiposExigidos(role));
        Assert.Empty(DocumentoRules.Pendencias(role, new List<Documento>(), Hoje));
    }

    [Fact]
    public void CombinedRole_ApprovedDocuments_ClearPendingItems()
    {
        var docs = new List<Documento>
        {
            Doc(DocumentoTipo.CNH),
            Doc(DocumentoTipo.CPF),
            Doc(DocumentoTipo.ComprovanteResidencia),
            Doc(DocumentoTipo.ComprovanteRenda),
        };

        var pending = DocumentoRules.Pendencias(
            PapelPessoa.Proprietario | PapelPessoa.Locatario | PapelPessoa.Fiador, docs, Hoje);

        Assert.Empty(pending);
    }
}
