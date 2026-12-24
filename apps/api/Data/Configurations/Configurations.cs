using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ImobiManager.Api.Data.Configurations;

public class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuarios");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Email).HasMaxLength(200).IsRequired();
        b.Property(x => x.SenhaHash).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Email).IsUnique();
        b.Property(x => x.Role).HasConversion<int>();
    }
}

public class PessoaConfiguration : IEntityTypeConfiguration<Pessoa>
{
    public void Configure(EntityTypeBuilder<Pessoa> b)
    {
        b.ToTable("pessoas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        b.Property(x => x.TipoPessoa).HasConversion<int>();
        b.Property(x => x.CpfCnpj).HasMaxLength(20);
        b.Property(x => x.Rg).HasMaxLength(20);
        b.Property(x => x.OrgaoEmissor).HasMaxLength(50);
        b.Property(x => x.Nacionalidade).HasMaxLength(60);
        b.Property(x => x.EstadoCivil).HasMaxLength(30);
        b.Property(x => x.Profissao).HasMaxLength(80);
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.Telefone).HasMaxLength(30);
        b.Property(x => x.EnderecoLogradouro).HasMaxLength(200);
        b.Property(x => x.EnderecoNumero).HasMaxLength(20);
        b.Property(x => x.EnderecoComplemento).HasMaxLength(100);
        b.Property(x => x.EnderecoBairro).HasMaxLength(100);
        b.Property(x => x.EnderecoCidade).HasMaxLength(100);
        b.Property(x => x.EnderecoUf).HasMaxLength(2);
        b.Property(x => x.EnderecoCep).HasMaxLength(10);
        b.Property(x => x.Observacoes);
        b.Property(x => x.Papeis).HasConversion<int>();
        b.HasIndex(x => x.CpfCnpj);
        b.HasMany(x => x.Documentos).WithOne(d => d.Pessoa!)
            .HasForeignKey(d => d.PessoaId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ImovelConfiguration : IEntityTypeConfiguration<Imovel>
{
    public void Configure(EntityTypeBuilder<Imovel> b)
    {
        b.ToTable("imoveis");
        b.HasKey(x => x.Id);
        b.Property(x => x.Codigo).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Codigo).IsUnique();
        b.Property(x => x.TipoImovel).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Logradouro).HasMaxLength(200).IsRequired();
        b.Property(x => x.Numero).HasMaxLength(20).IsRequired();
        b.Property(x => x.Complemento).HasMaxLength(100);
        b.Property(x => x.Bairro).HasMaxLength(100).IsRequired();
        b.Property(x => x.Cidade).HasMaxLength(100).IsRequired();
        b.Property(x => x.Uf).HasMaxLength(2).IsRequired();
        b.Property(x => x.Cep).HasMaxLength(10).IsRequired();
        b.Property(x => x.CondominioNome).HasMaxLength(120);
        b.Property(x => x.ValorAluguel).HasPrecision(18, 2);
        b.Property(x => x.ValorCondominio).HasPrecision(18, 2);
        b.Property(x => x.ValorIptu).HasPrecision(18, 2);
        b.Property(x => x.ValorVenda).HasPrecision(18, 2);
        b.Property(x => x.Finalidade).HasConversion<int>();
        b.Property(x => x.TaxaAdministracaoPercentual).HasPrecision(5, 2);
        b.Property(x => x.AreaUtil).HasPrecision(10, 2);
        b.Property(x => x.AreaTotal).HasPrecision(10, 2);
        b.Property(x => x.Descricao);
        b.Property(x => x.ObservacoesInternas);
        b.Property(x => x.AnuncioTitulo).HasMaxLength(150);
        b.Property(x => x.AnuncioDescricao);

        b.HasOne(x => x.Proprietario).WithMany()
            .HasForeignKey(x => x.ProprietarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(x => x.Fotos).WithOne(f => f.Imovel!)
            .HasForeignKey(f => f.ImovelId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ImovelFotoConfiguration : IEntityTypeConfiguration<ImovelFoto>
{
    public void Configure(EntityTypeBuilder<ImovelFoto> b)
    {
        b.ToTable("imovel_fotos");
        b.HasKey(x => x.Id);
        b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
        b.Property(x => x.NomeArquivo).HasMaxLength(200).IsRequired();
    }
}

public class DocumentoConfiguration : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> b)
    {
        b.ToTable("documentos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.NomeArquivoOriginal).HasMaxLength(200).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ObservacaoAnalise).HasMaxLength(500);

        b.HasMany(x => x.Acessos).WithOne(a => a.Documento!)
            .HasForeignKey(a => a.DocumentoId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.PessoaId, x.Tipo });
    }
}

public class DocumentoAcessoConfiguration : IEntityTypeConfiguration<DocumentoAcesso>
{
    public void Configure(EntityTypeBuilder<DocumentoAcesso> b)
    {
        b.ToTable("documento_acessos");
        b.HasKey(x => x.Id);
        b.Property(x => x.UsuarioNome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Acao).HasConversion<int>();
    }
}

public class ClausulaConfiguration : IEntityTypeConfiguration<Clausula>
{
    public void Configure(EntityTypeBuilder<Clausula> b)
    {
        b.ToTable("clausulas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Titulo).HasMaxLength(150).IsRequired();
        b.Property(x => x.Texto).IsRequired();
    }
}

public class ContratoConfiguration : IEntityTypeConfiguration<Contrato>
{
    public void Configure(EntityTypeBuilder<Contrato> b)
    {
        b.ToTable("contratos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Numero).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Numero).IsUnique();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Garantia).HasConversion<int>();
        b.Property(x => x.IndiceReajuste).HasConversion<int>();
        b.Property(x => x.ValorAluguel).HasPrecision(18, 2);
        b.Property(x => x.ValorCondominio).HasPrecision(18, 2);
        b.Property(x => x.ValorIptu).HasPrecision(18, 2);
        b.Property(x => x.TaxaAdministracaoPercentual).HasPrecision(5, 2);
        b.Property(x => x.ValorCaucao).HasPrecision(18, 2);
        b.Property(x => x.PercentualReajusteFixo).HasPrecision(5, 2);
        b.Property(x => x.MultaCobrada).HasPrecision(18, 2);
        b.Property(x => x.ClausulasTexto).IsRequired();
        b.Property(x => x.Observacoes);
        b.Property(x => x.MotivoEncerramento).HasMaxLength(500);

        b.HasOne(x => x.Imovel).WithMany(i => i.Contratos!)
            .HasForeignKey(x => x.ImovelId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(x => x.Partes).WithOne(p => p.Contrato!)
            .HasForeignKey(p => p.ContratoId).OnDelete(DeleteBehavior.Cascade);

        b.HasMany(x => x.Mensalidades).WithOne(m => m.Contrato!)
            .HasForeignKey(m => m.ContratoId).OnDelete(DeleteBehavior.Cascade);

        b.HasMany(x => x.Reajustes).WithOne(r => r.Contrato!)
            .HasForeignKey(r => r.ContratoId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContratoParteConfiguration : IEntityTypeConfiguration<ContratoParte>
{
    public void Configure(EntityTypeBuilder<ContratoParte> b)
    {
        b.ToTable("contrato_partes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Papel).HasConversion<int>();
        b.HasIndex(x => new { x.ContratoId, x.PessoaId }).IsUnique();
        b.HasOne(x => x.Pessoa).WithMany()
            .HasForeignKey(x => x.PessoaId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ReajusteConfiguration : IEntityTypeConfiguration<Reajuste>
{
    public void Configure(EntityTypeBuilder<Reajuste> b)
    {
        b.ToTable("reajustes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Indice).HasConversion<int>();
        b.Property(x => x.Percentual).HasPrecision(5, 2);
        b.Property(x => x.ValorAnterior).HasPrecision(18, 2);
        b.Property(x => x.ValorNovo).HasPrecision(18, 2);
    }
}

public class MensalidadeConfiguration : IEntityTypeConfiguration<Mensalidade>
{
    public void Configure(EntityTypeBuilder<Mensalidade> b)
    {
        b.ToTable("mensalidades");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.ValorAluguel).HasPrecision(18, 2);
        b.Property(x => x.ValorCondominio).HasPrecision(18, 2);
        b.Property(x => x.ValorIptu).HasPrecision(18, 2);
        b.Property(x => x.ValorPago).HasPrecision(18, 2);
        b.Property(x => x.Observacao).HasMaxLength(500);
        b.HasIndex(x => new { x.ContratoId, x.Competencia }).IsUnique();
        b.HasIndex(x => new { x.Status, x.Vencimento });
    }
}

public class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> b)
    {
        b.ToTable("leads");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.Telefone).HasMaxLength(30);
        b.Property(x => x.Mensagem);
        b.Property(x => x.Origem).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<int>();
        b.HasIndex(x => new { x.Status, x.CriadoEm });

        b.HasOne(x => x.Imovel).WithMany()
            .HasForeignKey(x => x.ImovelId).OnDelete(DeleteBehavior.SetNull);

        b.HasMany(x => x.Interacoes).WithOne(i => i.Lead!)
            .HasForeignKey(i => i.LeadId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class LeadInteracaoConfiguration : IEntityTypeConfiguration<LeadInteracao>
{
    public void Configure(EntityTypeBuilder<LeadInteracao> b)
    {
        b.ToTable("lead_interacoes");
        b.HasKey(x => x.Id);
        b.Property(x => x.UsuarioNome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Texto).IsRequired();
    }
}

public class VistoriaConfiguration : IEntityTypeConfiguration<Vistoria>
{
    public void Configure(EntityTypeBuilder<Vistoria> b)
    {
        b.ToTable("vistorias");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.ObservacoesGerais);
        b.Property(x => x.AcompanhanteLocatario).HasMaxLength(150);
        b.HasIndex(x => new { x.ContratoId, x.Tipo });

        b.HasOne(x => x.Contrato).WithMany()
            .HasForeignKey(x => x.ContratoId).OnDelete(DeleteBehavior.Cascade);

        b.HasMany(x => x.Itens).WithOne(i => i.Vistoria!)
            .HasForeignKey(i => i.VistoriaId).OnDelete(DeleteBehavior.Cascade);

        b.HasMany(x => x.Fotos).WithOne(f => f.Vistoria!)
            .HasForeignKey(f => f.VistoriaId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class VistoriaItemConfiguration : IEntityTypeConfiguration<VistoriaItem>
{
    public void Configure(EntityTypeBuilder<VistoriaItem> b)
    {
        b.ToTable("vistoria_itens");
        b.HasKey(x => x.Id);
        b.Property(x => x.Comodo).HasMaxLength(80).IsRequired();
        b.Property(x => x.Descricao).IsRequired();
    }
}

public class VistoriaFotoConfiguration : IEntityTypeConfiguration<VistoriaFoto>
{
    public void Configure(EntityTypeBuilder<VistoriaFoto> b)
    {
        b.ToTable("vistoria_fotos");
        b.HasKey(x => x.Id);
        b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
        b.Property(x => x.NomeArquivo).HasMaxLength(200).IsRequired();
    }
}

public class CobrancaConfiguration : IEntityTypeConfiguration<Cobranca>
{
    public void Configure(EntityTypeBuilder<Cobranca> b)
    {
        b.ToTable("cobrancas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Via).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Valor).HasPrecision(18, 2);
        b.Property(x => x.LinhaDigitavel).HasMaxLength(60);
        b.Property(x => x.PixCopiaECola).HasMaxLength(500);
        b.Property(x => x.Provedor).HasMaxLength(50).IsRequired();
        b.Property(x => x.Observacao).HasMaxLength(500);

        b.HasOne(x => x.Mensalidade).WithMany()
            .HasForeignKey(x => x.MensalidadeId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.MensalidadeId, x.Status });
    }
}

public class NotificacaoEnviadaConfiguration : IEntityTypeConfiguration<NotificacaoEnviada>
{
    public void Configure(EntityTypeBuilder<NotificacaoEnviada> b)
    {
        b.ToTable("notificacoes_enviadas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasConversion<int>();

        b.HasOne(x => x.Mensalidade).WithMany()
            .HasForeignKey(x => x.MensalidadeId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => x.Data);
        // Idempotency per (mensalidade, tipo, dia), also enforced by the database.
        b.HasIndex(x => new { x.MensalidadeId, x.Tipo, x.Data }).IsUnique();
    }
}
