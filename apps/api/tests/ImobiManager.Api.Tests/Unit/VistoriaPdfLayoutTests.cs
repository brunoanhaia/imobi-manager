using System.Text;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Pdf;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>#41 — laudo de vistoria com fotos em linha incompleta (8 fotos = 3+3+2) gera PDF válido.</summary>
public class VistoriaPdfLayoutTests
{
    [Fact]
    public void Gerar_ComFotosEmLinhaIncompleta_GeraPdfValido()
    {
        var contrato = new Contrato
        {
            Numero = "CT-2026-0001",
            DataInicio = new DateOnly(2026, 10, 5),
            DataFim = new DateOnly(2027, 10, 4),
            ValorAluguel = 2500m,
            Imovel = new Imovel
            {
                Codigo = "IM-00001",
                TipoImovel = TipoImovel.Apartamento,
                Logradouro = "Rua das Acácias",
                Numero = "100",
                Bairro = "Centro",
                Cidade = "São Paulo",
                Uf = "SP",
                Cep = "01000-000"
            }
        };
        contrato.Partes.Add(new ContratoParte
        {
            Papel = PartePapel.Locatario,
            Pessoa = new Pessoa { Nome = "Maria Aparecida Souza", CpfCnpj = "33366699957" }
        });

        var vistoria = new Vistoria
        {
            Tipo = VistoriaTipo.Entrada,
            Status = VistoriaStatus.Realizada,
            Data = new DateOnly(2026, 10, 5),
            Contrato = contrato
        };
        vistoria.Itens.Add(new VistoriaItem { Comodo = "Sala", Descricao = "Pintura nova." });
        for (var i = 0; i < 8; i++)
            vistoria.Fotos.Add(new VistoriaFoto { Ordem = i, NomeArquivo = $"foto-{i + 1}.jpg", StorageKey = $"k/{i}" });

        var pdf = new VistoriaPdfGenerator(Options.Create(new EmpresaOptions())).Gerar(vistoria);

        Assert.True(pdf.Length > 3000, $"PDF pequeno demais: {pdf.Length} bytes");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
