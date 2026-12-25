using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>Pipeline de leads (RF-LEAD-01): origem rastreável, corretor responsável, histórico.</summary>
public class LeadService(AppDbContext db, ICurrentUser currentUser)
{
    public async Task<PagedResult<LeadResumoDto>> ListarAsync(
        LeadStatus? status, LeadOrigem? origem, string? search, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = db.Leads.AsNoTracking().AsQueryable();

        if (status.HasValue) query = query.Where(l => l.Status == status.Value);
        if (origem.HasValue) query = query.Where(l => l.Origem == origem.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(l => l.Nome.ToLower().Contains(termo)
                || (l.Email != null && l.Email.ToLower().Contains(termo))
                || (l.Telefone != null && l.Telefone.Contains(termo)));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(l => l.CriadoEm)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(l => new LeadResumoDto(
                l.Id, l.Nome, l.Email, l.Telefone, l.Origem,
                l.ImovelId, l.Imovel != null ? l.Imovel.Codigo : null,
                l.CorretorResponsavelId, null,
                l.Status, l.CriadoEm))
            .ToListAsync();

        // Nomes dos corretores responsáveis em uma única consulta.
        var ids = items.Where(l => l.CorretorResponsavelId.HasValue).Select(l => l.CorretorResponsavelId!.Value).Distinct().ToList();
        if (ids.Count > 0)
        {
            var nomes = await db.Usuarios.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome);
            items = items.Select(l => l.CorretorResponsavelId.HasValue && nomes.TryGetValue(l.CorretorResponsavelId.Value, out var nome)
                ? l with { CorretorNome = nome }
                : l).ToList();
        }

        return new PagedResult<LeadResumoDto>(items, pag, tam, total);
    }

    public async Task<LeadDto> ObterAsync(int id)
    {
        var lead = await db.Leads.AsNoTracking()
            .Include(l => l.Imovel)
            .Include(l => l.Interacoes)
            .FirstOrDefaultAsync(l => l.Id == id)
            ?? throw new NotFoundException("Lead não encontrado.");

        string? corretorNome = null;
        if (lead.CorretorResponsavelId.HasValue)
            corretorNome = (await db.Usuarios.FindAsync(lead.CorretorResponsavelId.Value))?.Nome;

        return new LeadDto(
            lead.Id, lead.Nome, lead.Email, lead.Telefone, lead.Mensagem,
            lead.Origem,
            lead.ImovelId,
            lead.Imovel?.Codigo,
            lead.Imovel is null ? null : $"{lead.Imovel.Logradouro}, {lead.Imovel.Numero}, {lead.Imovel.Bairro}",
            lead.CorretorResponsavelId, corretorNome,
            lead.Status, lead.CriadoEm,
            lead.Interacoes.OrderBy(i => i.Data)
                .Select(i => new InteracaoDto(i.Id, i.UsuarioNome, i.Data, i.Texto))
                .ToList());
    }

    /// <summary>Criação vinda da API pública (site) — sem usuário autenticado, origem fixa.</summary>
    public async Task<LeadDto> CriarPublicoAsync(CreateLeadPublicoDto dto)
    {
        return await CriarAsync(dto.Nome, dto.Email, dto.Telefone, dto.Mensagem, dto.ImovelId, LeadOrigem.Site);
    }

    /// <summary>Criação manual pela equipe (ex.: contato recebido por WhatsApp/portal).</summary>
    public async Task<LeadDto> CriarManualAsync(CreateLeadManualDto dto)
    {
        return await CriarAsync(dto.Nome, dto.Email, dto.Telefone, dto.Mensagem, dto.ImovelId, dto.Origem);
    }

    private async Task<LeadDto> CriarAsync(
        string? nome, string? email, string? telefone, string? mensagem, int? imovelId, LeadOrigem origem)
    {
        if (!Enum.IsDefined(origem)) throw new ValidationException("Origem do lead inválida.");
        if (string.IsNullOrWhiteSpace(nome)) throw new ValidationException("O nome é obrigatório.");
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(telefone))
            throw new ValidationException("Informe ao menos e-mail ou telefone para contato.");
        if (!string.IsNullOrWhiteSpace(email) && !EmailValidator.IsSingleAddress(email))
            throw new ValidationException("O e-mail informado é inválido.");
        if (imovelId.HasValue && !await db.Imoveis.AnyAsync(i => i.Id == imovelId.Value))
            throw new ValidationException("Imóvel de interesse inexistente.");

        var lead = new Lead
        {
            Nome = nome.Trim(),
            Email = email?.Trim().ToLower(),
            Telefone = telefone?.Trim(),
            Mensagem = string.IsNullOrWhiteSpace(mensagem) ? null : mensagem.Trim(),
            Origem = origem,
            ImovelId = imovelId,
            Status = LeadStatus.Novo,
            Interacoes =
            {
                new LeadInteracao
                {
                    UsuarioNome = "Sistema",
                    Texto = $"Lead registrado com origem {origem}."
                }
            }
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();
        return await ObterAsync(lead.Id);
    }

    /// <summary>Atualiza status e/ou corretor responsável; registra a mudança no histórico.</summary>
    public async Task<LeadDto> AtualizarAsync(int id, UpdateLeadDto dto)
    {
        var lead = await db.Leads
            .Include(l => l.Interacoes)
            .FirstOrDefaultAsync(l => l.Id == id)
            ?? throw new NotFoundException("Lead não encontrado.");
        if (!Enum.IsDefined(dto.Status)) throw new ValidationException("Status do lead inválido.");

        var mudancas = new List<string>();

        if (lead.Status != dto.Status)
        {
            lead.Status = dto.Status;
            mudancas.Add($"status → {dto.Status}");
        }

        if (lead.CorretorResponsavelId != dto.CorretorResponsavelId)
        {
            if (dto.CorretorResponsavelId.HasValue)
            {
                var corretor = await db.Usuarios.FindAsync(dto.CorretorResponsavelId.Value)
                    ?? throw new ValidationException("Corretor responsável inexistente.");
                if (corretor.Role != UsuarioRole.Corretor && corretor.Role != UsuarioRole.Admin)
                    throw new ValidationException("O responsável deve ter perfil Corretor ou Admin.");
                if (!corretor.Ativo)
                    throw new ValidationException("O corretor responsável está inativo.");
            }
            lead.CorretorResponsavelId = dto.CorretorResponsavelId;
            mudancas.Add("corretor responsável atualizado");
        }

        if (mudancas.Count > 0)
        {
            lead.Interacoes.Add(new LeadInteracao
            {
                UsuarioId = currentUser.Id,
                UsuarioNome = currentUser.Nome,
                Texto = $"Atualização: {string.Join("; ", mudancas)}."
            });
            await db.SaveChangesAsync();
        }

        return await ObterAsync(id);
    }

    public async Task<LeadDto> AdicionarInteracaoAsync(int id, CreateInteracaoDto dto)
    {
        var lead = await db.Leads.Include(l => l.Interacoes)
            .FirstOrDefaultAsync(l => l.Id == id)
            ?? throw new NotFoundException("Lead não encontrado.");
        if (string.IsNullOrWhiteSpace(dto.Texto)) throw new ValidationException("Texto da interação é obrigatório.");

        lead.Interacoes.Add(new LeadInteracao
        {
            UsuarioId = currentUser.Id,
            UsuarioNome = currentUser.Nome,
            Texto = dto.Texto.Trim()
        });

        // Qualquer interação humana move o lead para "Em atendimento".
        if (lead.Status == LeadStatus.Novo)
            lead.Status = LeadStatus.EmAtendimento;

        await db.SaveChangesAsync();
        return await ObterAsync(id);
    }

    public async Task<int> ContarNovosAsync()
        => await db.Leads.CountAsync(l => l.Status == LeadStatus.Novo);

    /// <summary>Corretores e admins ativos — para atribuição de responsável em leads.</summary>
    public async Task<IReadOnlyList<(int Id, string Nome)>> ListarCorretoresAsync()
        => await db.Usuarios
            .Where(u => u.Ativo && (u.Role == UsuarioRole.Corretor || u.Role == UsuarioRole.Admin))
            .OrderBy(u => u.Nome)
            .Select(u => new ValueTuple<int, string>(u.Id, u.Nome))
            .ToListAsync();
}
