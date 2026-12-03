using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

public class ClausulaService(AppDbContext db)
{
    public async Task<IReadOnlyList<ClausulaDto>> ListarAsync(bool somenteAtivas)
    {
        var query = db.Clausulas.AsNoTracking().AsQueryable();
        if (somenteAtivas) query = query.Where(c => c.Ativa);
        return await query
            .OrderBy(c => c.Ordem).ThenBy(c => c.Id)
            .Select(c => new ClausulaDto(c.Id, c.Titulo, c.Texto, c.Ordem, c.Ativa, c.Versao, c.AtualizadoEm))
            .ToListAsync();
    }

    public async Task<ClausulaDto> CriarAsync(CreateUpdateClausulaDto dto)
    {
        Validar(dto);
        var clausula = new Clausula
        {
            Titulo = dto.Titulo.Trim(),
            Texto = dto.Texto.Trim(),
            Ordem = dto.Ordem,
            Ativa = dto.Ativa
        };
        db.Clausulas.Add(clausula);
        await db.SaveChangesAsync();
        return ToDto(clausula);
    }

    public async Task<ClausulaDto> AtualizarAsync(int id, CreateUpdateClausulaDto dto)
    {
        var clausula = await db.Clausulas.FindAsync(id)
            ?? throw new NotFoundException("Cláusula não encontrada.");
        Validar(dto);
        clausula.Titulo = dto.Titulo.Trim();
        clausula.Texto = dto.Texto.Trim();
        clausula.Ordem = dto.Ordem;
        clausula.Ativa = dto.Ativa;
        clausula.Versao++;
        clausula.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ToDto(clausula);
    }

    private static void Validar(CreateUpdateClausulaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Titulo)) throw new ValidationException("O título é obrigatório.");
        if (string.IsNullOrWhiteSpace(dto.Texto)) throw new ValidationException("O texto é obrigatório.");
    }

    private static ClausulaDto ToDto(Clausula c) =>
        new(c.Id, c.Titulo, c.Texto, c.Ordem, c.Ativa, c.Versao, c.AtualizadoEm);
}
