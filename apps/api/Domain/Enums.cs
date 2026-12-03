namespace ImobiManager.Api.Domain;

public enum TipoPessoa
{
    Fisica = 1,
    Juridica = 2
}

/// <summary>Papéis que uma pessoa pode exercer. Uma pessoa pode acumular papéis.</summary>
[Flags]
public enum PapelPessoa
{
    Nenhum = 0,
    Proprietario = 1,
    Locatario = 2,
    Fiador = 4,
    Corretor = 8
}

public enum TipoImovel
{
    Apartamento = 1,
    Casa = 2,
    SalaComercial = 3,
    Loja = 4,
    Galpao = 5,
    Terreno = 6,
    Rural = 7
}

/// <summary>Finalidade da oferta do imóvel: locação, venda ou ambas.</summary>
public enum FinalidadeImovel
{
    Locacao = 1,
    Venda = 2,
    Ambas = 3
}

public enum StatusImovel
{
    Disponivel = 1,
    Locado = 2,
    Reservado = 3,
    Inativo = 4
}

public enum DocumentoTipo
{
    RG = 1,
    CNH = 2,
    CPF = 3,
    ComprovanteResidencia = 4,
    ComprovanteRenda = 5,
    Holerite = 6,
    ContratoTrabalho = 7,
    IPTU = 8,
    MatriculaImovel = 9,
    Outro = 10
}

public enum DocumentoStatus
{
    EmAnalise = 1,
    Aprovado = 2,
    Rejeitado = 3
}

public enum GarantiaTipo
{
    Nenhuma = 1,
    Fiador = 2,
    Caucao = 3,
    SeguroFianca = 4
}

public enum IndiceReajuste
{
    IGPM = 1,
    IPCA = 2,
    PercentualFixo = 3
}

public enum ContratoStatus
{
    Ativo = 1,
    Encerrado = 2,
    Rescindido = 3
}

public enum MensalidadeStatus
{
    Pendente = 1,
    Pago = 2,
    Atrasado = 3,
    Cancelada = 4
}

public enum PartePapel
{
    Locatario = 1,
    Fiador = 2
}

public enum UsuarioRole
{
    Admin = 1,
    Corretor = 2,
    Financeiro = 3
}

public enum FormaPagamento
{
    Dinheiro = 1,
    Pix = 2,
    Transferencia = 3,
    Deposito = 4,
    Boleto = 5
}

public enum DocumentoAcaoAcesso
{
    Visualizacao = 1,
    Download = 2
}
