using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Storage;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

public class DocumentoService(AppDbContext db, IFileStorage storage, ICurrentUser currentUser)
{
    private const long TamanhoMaxBytes = 15 * 1024 * 1024; // 15 MB

    private static readonly Dictionary<DocumentoTipo, string> Rotulos = new()
    {
        [DocumentoTipo.RG] = "RG",
        [DocumentoTipo.CNH] = "CNH",
        [DocumentoTipo.CPF] = "CPF",
        [DocumentoTipo.ComprovanteResidencia] = "Comprovante de residência",
        [DocumentoTipo.ComprovanteRenda] = "Comprovante de renda",
        [DocumentoTipo.Holerite] = "Holerite",
        [DocumentoTipo.ContratoTrabalho] = "Contrato de trabalho",
        [DocumentoTipo.IPTU] = "IPTU",
        [DocumentoTipo.MatriculaImovel] = "Matrícula do imóvel",
        [DocumentoTipo.Outro] = "Outro"
    };

    public static string Rotulo(DocumentoTipo tipo) => Rotulos.GetValueOrDefault(tipo, tipo.ToString());

    /// <summary>Checklist completo da pessoa, por papel que ela exerce.</summary>
    public async Task<ChecklistDto> ChecklistAsync(int pessoaId)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var pessoa = await db.Pessoas.AsNoTracking()
            .Include(p => p.Documentos)
            .FirstOrDefaultAsync(p => p.Id == pessoaId)
            ?? throw new NotFoundException("Pessoa não encontrada.");

        // Exige checklist dos papéis que a pessoa possui; sem papel, lista todos os tipos (upload livre).
        var papeisParaChecklist = new List<PapelPessoa>();
        if (pessoa.Papeis.HasFlag(PapelPessoa.Locatario)) papeisParaChecklist.Add(PapelPessoa.Locatario);
        if (pessoa.Papeis.HasFlag(PapelPessoa.Fiador)) papeisParaChecklist.Add(PapelPessoa.Fiador);
        bool exigir = papeisParaChecklist.Count > 0;

        var pendentes = exigir
            ? DocumentoRules.Pendencias(pessoa.Papeis, pessoa.Documentos, hoje)
            : new List<DocumentoTipo>();

        var tipos = Enum.GetValues<DocumentoTipo>()
            .Where(t => t != DocumentoTipo.Outro)
            .ToList();

        var itens = tipos.Select(tipo =>
        {
            var exigido = exigir && papeisParaChecklist
                .Any(p => DocumentoRules.TiposExigidos(p).Contains(tipo));
            var melhor = pessoa.Documentos
                .Where(d => d.Tipo == tipo)
                .OrderByDescending(d => d.Status == DocumentoStatus.Aprovado)
                .ThenByDescending(d => d.EnviadoEm)
                .FirstOrDefault();
            return new ChecklistItemDto(
                Tipo: tipo,
                Exigido: exigido,
                Status: melhor?.Status,
                DocumentoId: melhor?.Id,
                Validade: melhor?.Validade,
                Pendente: pendentes.Contains(tipo));
        }).ToList();

        return new ChecklistDto(pessoa.Id, pessoa.Nome, pessoa.Papeis, itens);
    }

    /// <summary>Pendências documentais consolidadas por pessoa, para uma data de referência.</summary>
    public async Task<List<PendenciaDocumentalDto>> PendenciasParaContratoAsync(
        IEnumerable<(int PessoaId, PartePapel Papel)> partes, DateOnly dataReferencia)
    {
        var pendencias = new List<PendenciaDocumentalDto>();
        foreach (var (pessoaId, papelParte) in partes)
        {
            var pessoa = await db.Pessoas.AsNoTracking()
                .Include(p => p.Documentos)
                .FirstOrDefaultAsync(p => p.Id == pessoaId)
                ?? throw new NotFoundException($"Pessoa {pessoaId} não encontrada.");

            var papelFlag = papelParte == PartePapel.Locatario ? PapelPessoa.Locatario : PapelPessoa.Fiador;
            var tipos = DocumentoRules.Pendencias(papelFlag, pessoa.Documentos, dataReferencia);
            if (tipos.Count > 0)
                pendencias.Add(new PendenciaDocumentalDto(pessoa.Id, pessoa.Nome, papelParte, tipos));
        }
        return pendencias;
    }

    public async Task<DocumentoDto> EnviarAsync(int pessoaId, DocumentoTipo tipo, DateOnly? validade, IFormFile arquivo)
    {
        if (!Enum.IsDefined(tipo)) throw new ValidationException("Tipo de documento inválido.");
        var pessoa = await db.Pessoas.FirstOrDefaultAsync(p => p.Id == pessoaId)
            ?? throw new NotFoundException("Pessoa não encontrada.");
        var (content, kind) = await FileSignature.ValidateAsync(arquivo, FileSignature.DocumentKinds, TamanhoMaxBytes);
        if (validade.HasValue && validade.Value < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ValidationException("A validade do documento deve ser futura.");

        var contentType = FileSignature.ContentType(kind);
        var documento = new Documento
        {
            PessoaId = pessoaId,
            Tipo = tipo,
            NomeArquivoOriginal = FileSignature.SafeDisplayName(arquivo.FileName),
            ContentType = contentType,
            TamanhoBytes = content.Length,
            Status = DocumentoStatus.EmAnalise,
            Validade = validade
        };

        var savedKey = string.Empty;
        try
        {
            await using var stream = new MemoryStream(content);
            savedKey = await storage.SaveAsync($"documentos/{pessoaId}", $"documento{FileSignature.Extension(kind)}", stream, contentType);
            documento.StorageKey = savedKey;
            db.Documentos.Add(documento);
            await db.SaveChangesAsync();
        }
        catch
        {
            if (savedKey.Length > 0) await storage.DeleteAllQuietlyAsync([savedKey]);
            throw;
        }
        return await ObterAsync(documento.Id);
    }

    public async Task<DocumentoDto> ObterAsync(int documentoId)
    {
        var d = await db.Documentos.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == documentoId)
            ?? throw new NotFoundException("Documento não encontrado.");
        return (await MapearAsync(new List<Documento> { d }))[0];
    }

    /// <summary>Histórico completo de documentos da pessoa (substituições e re-análises).</summary>
    public async Task<IReadOnlyList<DocumentoDto>> ListarPorPessoaAsync(int pessoaId)
    {
        if (!await db.Pessoas.AnyAsync(p => p.Id == pessoaId))
            throw new NotFoundException("Pessoa não encontrada.");
        var docs = await db.Documentos.AsNoTracking()
            .Where(d => d.PessoaId == pessoaId)
            .OrderByDescending(d => d.EnviadoEm)
            .ToListAsync();
        return await MapearAsync(docs);
    }

    private async Task<IReadOnlyList<DocumentoDto>> MapearAsync(List<Documento> docs)
    {
        var analisadoresIds = docs.Where(d => d.AnalisadoPorId.HasValue)
            .Select(d => d.AnalisadoPorId!.Value).Distinct().ToList();
        var nomes = analisadoresIds.Count == 0
            ? new Dictionary<int, string?>()
            : await db.Usuarios.Where(u => analisadoresIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => (string?)u.Nome);

        return docs.Select(d => new DocumentoDto(
            d.Id, d.PessoaId, d.Tipo, d.NomeArquivoOriginal, d.ContentType, d.TamanhoBytes,
            d.Status, d.ObservacaoAnalise, d.Validade, d.EnviadoEm, d.AnalisadoEm,
            d.AnalisadoPorId.HasValue && nomes.TryGetValue(d.AnalisadoPorId.Value, out var nome) ? nome : null)).ToList();
    }

    public async Task<DocumentoDto> AnalisarAsync(int documentoId, AnaliseDocumentoDto dto)
    {
        if (dto.Status is not (DocumentoStatus.Aprovado or DocumentoStatus.Rejeitado))
            throw new ValidationException("A análise deve aprovar ou rejeitar o documento.");
        var d = await db.Documentos.FirstOrDefaultAsync(x => x.Id == documentoId)
            ?? throw new NotFoundException("Documento não encontrado.");
        if (d.Status == DocumentoStatus.Aprovado)
            throw new ConflictException("Documento já aprovado. Envie um novo documento se necessário.");
        if (dto.Status == DocumentoStatus.Aprovado && d.Validade.HasValue &&
            d.Validade.Value < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ValidationException("Documento vencido não pode ser aprovado. Solicite um novo envio.");

        d.Status = dto.Status;
        d.ObservacaoAnalise = string.IsNullOrWhiteSpace(dto.Observacao) ? null : dto.Observacao.Trim();
        d.AnalisadoEm = DateTime.UtcNow;
        d.AnalisadoPorId = currentUser.Id;
        await db.SaveChangesAsync();
        return await ObterAsync(documentoId);
    }

    /// <summary>Download com trilha de auditoria (LGPD).</summary>
    public async Task<(Stream Stream, string ContentType, string NomeArquivo)> BaixarAsync(int documentoId, CancellationToken ct = default)
    {
        var d = await db.Documentos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == documentoId, ct)
            ?? throw new NotFoundException("Documento não encontrado.");

        var (stream, contentType) = await storage.OpenReadAsync(d.StorageKey, ct);

        try
        {
            db.DocumentoAcessos.Add(new DocumentoAcesso
            {
                DocumentoId = documentoId,
                UsuarioId = currentUser.Id,
                UsuarioNome = currentUser.Nome,
                Acao = DocumentoAcaoAcesso.Download
            });
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }

        return (stream, contentType, d.NomeArquivoOriginal);
    }

    /// <summary>Pessoas locatárias/fiadoras com pendência documental (dashboard).</summary>
    public async Task<List<PendenciaDashboardDto>> PendenciasGeraisAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var pessoas = await db.Pessoas.AsNoTracking()
            .Where(p => p.Ativo && (p.Papeis & (PapelPessoa.Locatario | PapelPessoa.Fiador)) != 0)
            .Select(p => new { p.Id, p.Nome, p.Papeis })
            .ToListAsync();
        var ids = pessoas.Select(p => p.Id).ToList();

        // Only approved and valid documents matter for pending items: skip the full history.
        var aprovados = await db.Documentos.AsNoTracking()
            .Where(d => ids.Contains(d.PessoaId) &&
                d.Status == DocumentoStatus.Aprovado &&
                (d.Validade == null || d.Validade >= hoje))
            .Select(d => new { d.PessoaId, d.Tipo, d.Validade })
            .ToListAsync();
        var porPessoa = aprovados.ToLookup(d => d.PessoaId);

        return pessoas
            .Select(p => new
            {
                Pessoa = p,
                Pendencias = DocumentoRules.Pendencias(p.Papeis, porPessoa[p.Id]
                    .Select(d => new Documento
                    {
                        PessoaId = p.Id,
                        Tipo = d.Tipo,
                        Status = DocumentoStatus.Aprovado,
                        Validade = d.Validade
                    }).ToList(), hoje)
            })
            .Where(x => x.Pendencias.Count > 0)
            .Select(x => new PendenciaDashboardDto(x.Pessoa.Id, x.Pessoa.Nome, x.Pessoa.Papeis, x.Pendencias))
            .ToList();
    }
}
