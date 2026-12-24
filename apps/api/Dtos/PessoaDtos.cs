using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateUpdatePessoaDto(
    [param: Required, MaxLength(150)] string Nome,
    [param: EnumDataType(typeof(TipoPessoa))] TipoPessoa TipoPessoa,
    [param: MaxLength(20)] string? CpfCnpj,
    [param: MaxLength(20)] string? Rg,
    [param: MaxLength(50)] string? OrgaoEmissor,
    [param: MaxLength(60)] string? Nacionalidade,
    [param: MaxLength(30)] string? EstadoCivil,
    [param: MaxLength(80)] string? Profissao,
    [param: EmailAddress, MaxLength(200)] string? Email,
    [param: MaxLength(30)] string? Telefone,
    [param: MaxLength(200)] string? EnderecoLogradouro,
    [param: MaxLength(20)] string? EnderecoNumero,
    [param: MaxLength(100)] string? EnderecoComplemento,
    [param: MaxLength(100)] string? EnderecoBairro,
    [param: MaxLength(100)] string? EnderecoCidade,
    [param: MaxLength(2)] string? EnderecoUf,
    [param: MaxLength(10)] string? EnderecoCep,
    PapelPessoa Papeis,
    string? Observacoes
);

public record PessoaDto(
    int Id,
    string Nome,
    TipoPessoa TipoPessoa,
    string? CpfCnpj,
    string? Rg,
    string? OrgaoEmissor,
    string? Nacionalidade,
    string? EstadoCivil,
    string? Profissao,
    string? Email,
    string? Telefone,
    string? EnderecoLogradouro,
    string? EnderecoNumero,
    string? EnderecoComplemento,
    string? EnderecoBairro,
    string? EnderecoCidade,
    string? EnderecoUf,
    string? EnderecoCep,
    PapelPessoa Papeis,
    bool Ativo,
    string? Observacoes,
    DateTime CriadoEm,
    int TotalDocumentos,
    int Pendencias
);

public record PessoaResumoDto(
    int Id,
    string Nome,
    TipoPessoa TipoPessoa,
    string? CpfCnpj,
    string? Email,
    string? Telefone,
    PapelPessoa Papeis,
    bool Ativo
);
