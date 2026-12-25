namespace ImobiManager.Api.Domain;

public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SenhaHash { get; set; } = string.Empty;
    public UsuarioRole Role { get; set; } = UsuarioRole.Corretor;
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>Bumped on deactivation, role change or password change to revoke already issued JWTs.</summary>
    public int TokenVersion { get; set; }
}

public class Pessoa
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public TipoPessoa TipoPessoa { get; set; } = TipoPessoa.Fisica;
    public string? CpfCnpj { get; set; }
    public string? Rg { get; set; }
    public string? OrgaoEmissor { get; set; }
    public string? Nacionalidade { get; set; }
    public string? EstadoCivil { get; set; }
    public string? Profissao { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }

    public string? EnderecoLogradouro { get; set; }
    public string? EnderecoNumero { get; set; }
    public string? EnderecoComplemento { get; set; }
    public string? EnderecoBairro { get; set; }
    public string? EnderecoCidade { get; set; }
    public string? EnderecoUf { get; set; }
    public string? EnderecoCep { get; set; }

    public PapelPessoa Papeis { get; set; } = PapelPessoa.Nenhum;
    public bool Ativo { get; set; } = true;
    public string? Observacoes { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Documento> Documentos { get; set; } = new();
}
