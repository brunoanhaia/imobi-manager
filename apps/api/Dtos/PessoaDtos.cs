using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateUpdatePessoaDto(
    [Required, MaxLength(150)] string Nome,
    [EnumDataType(typeof(TipoPessoa))] TipoPessoa TipoPessoa,
    [MaxLength(20)] string? CpfCnpj,
    [MaxLength(20)] string? Rg,
    [MaxLength(50)] string? OrgaoEmissor,
    [MaxLength(60)] string? Nacionalidade,
    [MaxLength(30)] string? EstadoCivil,
    [MaxLength(80)] string? Profissao,
    [OptionalEmail, MaxLength(200)] string? Email,
    [MaxLength(30)] string? Telefone,
    [MaxLength(200)] string? EnderecoLogradouro,
    [MaxLength(20)] string? EnderecoNumero,
    [MaxLength(100)] string? EnderecoComplemento,
    [MaxLength(100)] string? EnderecoBairro,
    [MaxLength(100)] string? EnderecoCidade,
    [MaxLength(2)] string? EnderecoUf,
    [MaxLength(10)] string? EnderecoCep,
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
