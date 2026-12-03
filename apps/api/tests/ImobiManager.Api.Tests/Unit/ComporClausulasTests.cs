using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>RF-CONT-05: composição do texto consolidado de cláusulas.</summary>
public class ComporClausulasTests
{
    private static Imovel Imovel() => new()
    {
        Codigo = "IM-00001",
        Logradouro = "Rua das Acácias", Numero = "123", Bairro = "Vila Mariana",
        Cidade = "São Paulo", Uf = "SP", Cep = "04103-000",
    };

    private static CreateContratoDto Dto(GarantiaTipo garantia = GarantiaTipo.Fiador, decimal? caucao = null, string? seguradora = null) => new(
        ImovelId: 1,
        DataInicio: new DateOnly(2026, 12, 15), DataFim: new DateOnly(2027, 12, 14), DiaVencimento: 10,
        ValorAluguel: 4200m, ValorCondominio: 450m, ValorIptu: 120m, TaxaAdministracaoPercentual: 10m,
        Garantia: garantia, ValorCaucao: caucao, SeguroFiancaNome: seguradora,
        IndiceReajuste: IndiceReajuste.IGPM, PercentualReajusteFixo: null, MultaRescisoriaAluguais: 3,
        Partes: new List<CreateParteDto> { new(3, PartePapel.Locatario) },
        ClausulaIds: new List<int>(),
        ClausulasExtras: "Animal de estimação de pequeno porte permitido.",
        Observacoes: null);

    private static readonly Clausula ClausulaDemo = new()
    {
        Titulo = "Da conservação do imóvel",
        Texto = "O LOCATÁRIO obriga-se a conservar o imóvel com o zelo devido.",
    };

    [Fact]
    public void SecoesObrigatorias_EstaoPresentesENumeradas()
    {
        var texto = ContratoService.ComporClausulas(Dto(), Imovel(), new[] { ClausulaDemo });

        Assert.StartsWith("## 1ª — DO OBJETO", texto);
        Assert.Contains("## 2ª — DO VALOR E DO PAGAMENTO", texto);
        Assert.Contains("## 3ª — DOS ENCARGOS", texto);
        Assert.Contains("## 4ª — DO REAJUSTE", texto);
        Assert.Contains("## 5ª — DA GARANTIA", texto);
        Assert.Contains("## 6ª — DA DURAÇÃO E DA PRORROGAÇÃO", texto);
        Assert.Contains("## 7ª — DA RESCISÃO E DA MULTA", texto);
        Assert.Contains("## 8ª — DA CONSERVAÇÃO DO IMÓVEL", texto);
        Assert.Contains("## 9ª — DISPOSIÇÕES ESPECIAIS", texto);
    }

    [Fact]
    public void EnderecoDoImovel_ConstaNaClausulaDoObjeto()
    {
        var texto = ContratoService.ComporClausulas(Dto(), Imovel(), Array.Empty<Clausula>());

        Assert.Contains("Rua das Acácias, 123", texto);
        Assert.Contains("IM-00001", texto);
    }

    [Fact]
    public void GarantiaPorCaucao_MencionaValorEDeposito()
    {
        var texto = ContratoService.ComporClausulas(Dto(GarantiaTipo.Caucao, caucao: 8400m), Imovel(), Array.Empty<Clausula>());

        Assert.Contains("art. 38", texto);
        Assert.Contains("R$ 8.400,00", texto);
    }

    [Fact]
    public void GarantiaPorSeguro_MencionaSeguradora()
    {
        var texto = ContratoService.ComporClausulas(Dto(GarantiaTipo.SeguroFianca, seguradora: "Tokio Marine"), Imovel(), Array.Empty<Clausula>());

        Assert.Contains("Tokio Marine", texto);
        Assert.Contains("art. 37", texto);
    }

    [Fact]
    public void GarantiaNenhuma_MencionaParagrafoUnicoDoArt37()
    {
        var texto = ContratoService.ComporClausulas(Dto(GarantiaTipo.Nenhuma), Imovel(), Array.Empty<Clausula>());

        Assert.Contains("sem garantia", texto);
    }

    [Fact]
    public void ClausesDaBibliotecaEntramAposAsObrigatorias()
    {
        var texto = ContratoService.ComporClausulas(Dto(), Imovel(), new[] { ClausulaDemo });

        // A seção da biblioteca preserva o título cadastrado.
        Assert.Contains("## 8ª — DA CONSERVAÇÃO DO IMÓVEL", texto);
        Assert.Contains(ClausulaDemo.Texto, texto);
    }

    [Fact]
    public void ExtrasSemConteudo_NaoGeramSecao()
    {
        var dto = Dto() with { ClausulasExtras = null };
        var texto = ContratoService.ComporClausulas(dto, Imovel(), Array.Empty<Clausula>());

        Assert.DoesNotContain("DISPOSIÇÕES ESPECIAIS", texto);
    }
}
