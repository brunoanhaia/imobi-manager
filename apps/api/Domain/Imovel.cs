namespace ImobiManager.Api.Domain;

public class Imovel
{
    public int Id { get; set; }
    /// <summary>Código de referência interno (IM-00001), gerado automaticamente.</summary>
    public string Codigo { get; set; } = string.Empty;

    public TipoImovel TipoImovel { get; set; } = TipoImovel.Apartamento;
    public StatusImovel Status { get; set; } = StatusImovel.Disponivel;

    public int ProprietarioId { get; set; }
    public Pessoa? Proprietario { get; set; }

    // Endereço
    public string Logradouro { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string? Complemento { get; set; }
    public string Bairro { get; set; } = string.Empty;
    public string Cidade { get; set; } = string.Empty;
    public string Uf { get; set; } = string.Empty;
    public string Cep { get; set; } = string.Empty;
    public string? CondominioNome { get; set; }

    // Características
    public int Quartos { get; set; }
    public int Banheiros { get; set; }
    public int Vagas { get; set; }
    public decimal? AreaUtil { get; set; }
    public decimal? AreaTotal { get; set; }

    // Valores
    public decimal ValorAluguel { get; set; }
    public decimal ValorCondominio { get; set; }
    public decimal ValorIptu { get; set; }
    /// <summary>Percentual da taxa de administração cobrado ao proprietário (ex.: 10 = 10%).</summary>
    public decimal TaxaAdministracaoPercentual { get; set; } = 10m;

    public string? Descricao { get; set; }
    public string? ObservacoesInternas { get; set; }

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<ImovelFoto> Fotos { get; set; } = new();
    public List<Contrato> Contratos { get; set; } = new();
}

public class ImovelFoto
{
    public int Id { get; set; }
    public int ImovelId { get; set; }
    public Imovel? Imovel { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string NomeArquivo { get; set; } = string.Empty;
    public int Ordem { get; set; }
    public bool Capa { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
