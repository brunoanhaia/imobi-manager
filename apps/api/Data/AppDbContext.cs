using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Pessoa> Pessoas => Set<Pessoa>();
    public DbSet<Imovel> Imoveis => Set<Imovel>();
    public DbSet<ImovelFoto> ImovelFotos => Set<ImovelFoto>();
    public DbSet<Documento> Documentos => Set<Documento>();
    public DbSet<DocumentoAcesso> DocumentoAcessos => Set<DocumentoAcesso>();
    public DbSet<Clausula> Clausulas => Set<Clausula>();
    public DbSet<Contrato> Contratos => Set<Contrato>();
    public DbSet<ContratoParte> ContratoPartes => Set<ContratoParte>();
    public DbSet<Reajuste> Reajustes => Set<Reajuste>();
    public DbSet<Mensalidade> Mensalidades => Set<Mensalidade>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadInteracao> LeadInteracoes => Set<LeadInteracao>();
    public DbSet<Vistoria> Vistorias => Set<Vistoria>();
    public DbSet<VistoriaItem> VistoriaItens => Set<VistoriaItem>();
    public DbSet<VistoriaFoto> VistoriaFotos => Set<VistoriaFoto>();
    public DbSet<Cobranca> Cobrancas => Set<Cobranca>();
    public DbSet<NotificacaoEnviada> NotificacoesEnviadas => Set<NotificacaoEnviada>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
