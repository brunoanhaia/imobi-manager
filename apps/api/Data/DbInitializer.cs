using System.Text.RegularExpressions;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Pdf;
using ImobiManager.Api.Services;
using ImobiManager.Api.Storage;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Data;

/// <summary>
/// Cria o banco (se inexistente), aplica migrations e semeia dados de
/// demonstração de forma idempotente (RNF-INFRA-01/02).
/// Demo data and database creation only run in Development/Testing; any other
/// environment (Production included) just applies migrations and, on an empty
/// user table, bootstraps the initial admin from Bootstrap:AdminEmail/AdminPassword.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider rootServices, IHostEnvironment environment)
    {
        var configuration = rootServices.GetRequiredService<IConfiguration>();
        var cs = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("ConnectionStrings:Database não configurado.");

        // Demo seed and CREATE DATABASE (needs elevated privileges) are dev-only.
        var demo = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        if (demo) await EnsureDatabaseAsync(cs);

        var scopeFactory = rootServices.GetRequiredService<IServiceScopeFactory>();
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // MigrateAsync also creates a missing database, so non-demo environments must verify it exists first.
        if (!demo && !await db.Database.CanConnectAsync())
            throw new InvalidOperationException(
                $"Banco \"{new NpgsqlConnectionStringBuilder(cs).Database}\" inexistente ou inacessível. " +
                "Crie o banco antes de iniciar fora de Development/Testing (CREATE DATABASE não é executado aqui).");

        await db.Database.MigrateAsync();
        if (demo)
            await SeedAsync(db, scope.ServiceProvider.GetRequiredService<IFileStorage>(), configuration);
        else
            await BootstrapAdminAsync(db, configuration,
                rootServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbInitializer)));
    }

    /// <summary>
    /// Creates the initial Admin on a brand-new production database. Never seeds demo data.
    /// </summary>
    private static async Task BootstrapAdminAsync(AppDbContext db, IConfiguration configuration, ILogger logger)
    {
        if (await db.Usuarios.AnyAsync()) return;

        var senha = configuration["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(senha) || senha.Length < 8)
        {
            logger.LogWarning(
                "Banco sem usuários: defina Bootstrap__AdminPassword (mínimo 8 caracteres) para criar o admin inicial.");
            return;
        }

        db.Usuarios.Add(new Usuario
        {
            Nome = TextoOu(configuration, "Bootstrap:AdminNome", "Administrador"),
            Email = EmailOu(configuration, "Bootstrap:AdminEmail", "admin@imobiliaria.local"),
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(senha),
            Role = UsuarioRole.Admin
        });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Concurrent boot on an empty table: the other instance won the unique Email index.
            if (!await db.Usuarios.AsNoTracking().AnyAsync()) throw;
            logger.LogWarning(ex, "Admin inicial já criado por outra instância; bootstrap ignorado.");
            return;
        }
        logger.LogWarning("Admin inicial criado via Bootstrap__*; remova Bootstrap__AdminPassword do ambiente.");
    }

    /// <summary>Cria o banco se inexistente. O nome é validado por regex antes de interpolar (não aceita parâmetro).</summary>
    private static async Task EnsureDatabaseAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var database = builder.Database;
        if (string.IsNullOrEmpty(database) || !Regex.IsMatch(database, @"^[a-zA-Z_][a-zA-Z0-9_]*$"))
            throw new InvalidOperationException("Nome de banco inválido na connection string.");

        builder.Database = "postgres";
        await using var conn = new NpgsqlConnection(builder.ConnectionString);
        await conn.OpenAsync();

        await using var check = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @nome", conn);
        check.Parameters.AddWithValue("nome", database);
        if (await check.ExecuteScalarAsync() is not null) return;

        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", conn);
        await create.ExecuteNonQueryAsync();
    }

    /// <summary>Blank or whitespace-only env values (e.g. `VAR:-`) fall back to the default.</summary>
    private static string TextoOu(IConfiguration configuration, string chave, string padrao)
    {
        var valor = configuration[chave];
        return string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
    }

    /// <summary>
    /// E-mail do ambiente validado e em minúsculas: o login compara com o e-mail normalizado.
    /// </summary>
    private static string EmailOu(IConfiguration configuration, string chave, string padrao)
    {
        try
        {
            return UsuarioService.ValidarEmail(TextoOu(configuration, chave, padrao));
        }
        catch (ValidationException)
        {
            throw new InvalidOperationException(
                $"{chave.Replace(":", "__")} inválido: defina um e-mail válido ou remova a variável.");
        }
    }

    /// <summary>Senha inicial do seed: obrigatória apenas em banco vazio, sempre vinda do ambiente.</summary>
    private static string SenhaSeed(IConfiguration configuration, string chave)
    {
        var valor = configuration[chave];
        if (string.IsNullOrWhiteSpace(valor) || valor.Length < 12)
            throw new InvalidOperationException(
                $"Seed de demonstração requer {chave.Replace(":", "__")} (mínimo 12 caracteres). " +
                "Defina no .env ou remova o seed em produção.");
        return valor;
    }

    private static async Task SeedAsync(AppDbContext db, IFileStorage storage, IConfiguration configuration)
    {
        if (!configuration.GetValue("Seed:Enabled", true)) return;

        // Idempotente: só popula na primeira execução.
        if (await db.Usuarios.AnyAsync()) return;

        // Senhas de demonstração vêm do ambiente (Seed__*), nunca do código.
        var senhaAdmin = SenhaSeed(configuration, "Seed:AdminPassword");
        var senhaCorretora = SenhaSeed(configuration, "Seed:CorretorPassword");
        var senhaFinanceiro = SenhaSeed(configuration, "Seed:FinanceiroPassword");

        // -------------------------------------------------------------- usuários (troque as senhas!)
        var admin = new Usuario
        {
            Nome = "Administrador",
            Email = EmailOu(configuration, "Seed:AdminEmail", "admin@imobiliaria.local"),
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(senhaAdmin), Role = UsuarioRole.Admin
        };
        var corretora = new Usuario
        {
            Nome = "Ana Corretora",
            Email = EmailOu(configuration, "Seed:CorretorEmail", "corretora@imobiliaria.local"),
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(senhaCorretora), Role = UsuarioRole.Corretor
        };
        var financeiro = new Usuario
        {
            Nome = "Carlos Financeiro",
            Email = EmailOu(configuration, "Seed:FinanceiroEmail", "financeiro@imobiliaria.local"),
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(senhaFinanceiro), Role = UsuarioRole.Financeiro
        };
        db.Usuarios.AddRange(admin, corretora, financeiro);
        await db.SaveChangesAsync();

        // -------------------------------------------------------------- cláusulas padrão
        var clausulas = new List<Clausula>
        {
            new() { Ordem = 10, Titulo = "Da conservação do imóvel", Texto = "O LOCATÁRIO obriga-se a conservar o imóvel com o mesmo zelo com que o recebe, respondendo por danos causados por si, seus dependentes, prepostos ou visitantes, bem como por despesas de pequenos reparos decorrentes do uso normal, conforme art. 23 da Lei nº 8.245/91." },
            new() { Ordem = 20, Titulo = "Das reformas e benfeitorias", Texto = "Qualquer modificação ou reforma no imóvel dependerá de autorização prévia e por escrito do LOCADOR. As benfeitorias úteis e voluptuárias introduzidas pelo LOCATÁRIO poderão ser retiradas por este ao final da locação, desde que a retirada não afete a estrutura do imóvel, nos termos do art. 35 da Lei nº 8.245/91." },
            new() { Ordem = 30, Titulo = "Do seguro de incêndio", Texto = "O LOCATÁRIO obriga-se a manter, durante toda a vigência da locação, seguro de incêndio do imóvel, com apólice emitida por seguradora idônea, conforme determina o art. 22, inciso X, da Lei nº 8.245/91, na forma que vier a ser regulamentada." },
            new() { Ordem = 40, Titulo = "Da proibição de sublocação", Texto = "É expressamente vedada a sublocação, cessão ou empréstimo, total ou parcial, dos direitos oriundos deste contrato, sob pena de rescisão contratual e retenção dos valores pagos, conforme art. 13 da Lei nº 8.245/91." },
            new() { Ordem = 50, Titulo = "Das visitas e vistorias", Texto = "Fica facultado ao LOCADOR, ou a quem o representar, vistoriar o imóvel para verificar seu estado de conservação, mediante aviso prévio de 24 (vinte e quatro) horas, sem caracterizar violação à privacidade do LOCATÁRIO." },
            new() { Ordem = 60, Titulo = "Da devolução do imóvel", Texto = "Ao final da locação, o LOCATÁRIO restituirá o imóvel nas mesmas condições em que o recebeu, salvo as deteriorações decorrentes do seu uso normal. Na ausência de acordo sobre a restituição, o LOCATÁRIO pagará, até a desocupação, o aluguel ajustado, conforme art. 74 da Lei nº 8.245/91." },
            new() { Ordem = 70, Titulo = "Da comunicação entre as partes", Texto = "Todas as notificações entre as partes serão feitas por escrito, por e-mail declarado neste contrato, cartório ou outra forma que comprove a ciência do destinatário." },
            new() { Ordem = 80, Titulo = "Do foro elegito", Texto = "Fica eleito o foro da comarca da situação do imóvel para dirimir quaisquer controvérsias oriundas deste contrato, com renúncia a qualquer outro, por mais privilegiado que seja." }
        };
        db.Clausulas.AddRange(clausulas);
        await db.SaveChangesAsync();

        // -------------------------------------------------------------- pessoas
        var proprietario1 = new Pessoa
        {
            Nome = "João Batista Almeida", TipoPessoa = TipoPessoa.Fisica, CpfCnpj = "11144477735",
            Nacionalidade = "brasileiro", EstadoCivil = "casado", Profissao = "engenheiro",
            Email = "joao.almeida@email.com", Telefone = "(11) 98888-0001",
            EnderecoLogradouro = "Rua Domingos de Morais", EnderecoNumero = "2200", EnderecoBairro = "Vila Mariana",
            EnderecoCidade = "São Paulo", EnderecoUf = "SP", EnderecoCep = "04077-200",
            Papeis = PapelPessoa.Proprietario
        };
        var proprietario2 = new Pessoa
        {
            Nome = "Construtora Horizonte Ltda", TipoPessoa = TipoPessoa.Juridica, CpfCnpj = "11222333000181",
            Email = "contato@horizonteconstrutora.com.br", Telefone = "(11) 3333-0002",
            EnderecoLogradouro = "Av. Brigadeiro Faria Lima", EnderecoNumero = "1500", EnderecoBairro = "Jardim Paulistano",
            EnderecoCidade = "São Paulo", EnderecoUf = "SP", EnderecoCep = "01452-002",
            Papeis = PapelPessoa.Proprietario
        };
        var locatarioComDocs = new Pessoa
        {
            Nome = "Maria Aparecida Souza", TipoPessoa = TipoPessoa.Fisica, CpfCnpj = "33366699957",
            Rg = "34.567.890-1", OrgaoEmissor = "SSP/SP", Nacionalidade = "brasileira",
            EstadoCivil = "solteira", Profissao = "professora",
            Email = "maria.souza@email.com", Telefone = "(11) 97777-0003",
            EnderecoLogradouro = "Rua Fradique Coutinho", EnderecoNumero = "921", EnderecoBairro = "Vila Madalena",
            EnderecoCidade = "São Paulo", EnderecoUf = "SP", EnderecoCep = "05416-011",
            Papeis = PapelPessoa.Locatario
        };
        var locatarioSemDocs = new Pessoa
        {
            Nome = "Pedro Henrique Lima", TipoPessoa = TipoPessoa.Fisica, CpfCnpj = "44477700083",
            Email = "pedro.lima@email.com", Telefone = "(11) 96666-0004",
            EnderecoLogradouro = "Rua Harmonia", EnderecoNumero = "500", EnderecoBairro = "Vila Madalena",
            EnderecoCidade = "São Paulo", EnderecoUf = "SP", EnderecoCep = "05435-000",
            Papeis = PapelPessoa.Locatario
        };
        var fiador = new Pessoa
        {
            Nome = "Antônio Carlos Ferreira", TipoPessoa = TipoPessoa.Fisica, CpfCnpj = "55588811194",
            Rg = "45.678.901-2", OrgaoEmissor = "SSP/SP", Nacionalidade = "brasileiro",
            EstadoCivil = "casado", Profissao = "comerciante",
            Email = "antonio.ferreira@email.com", Telefone = "(11) 95555-0005",
            EnderecoLogradouro = "Rua Teodoro Sampaio", EnderecoNumero = "1520", EnderecoBairro = "Pinheiros",
            EnderecoCidade = "São Paulo", EnderecoUf = "SP", EnderecoCep = "05406-200",
            Papeis = PapelPessoa.Fiador
        };
        db.Pessoas.AddRange(proprietario1, proprietario2, locatarioComDocs, locatarioSemDocs, fiador);
        await db.SaveChangesAsync();

        // -------------------------------------------------------------- documentos aprovados (demonstração)
        // Locatária e fiador com checklist completo; o locatário "Pedro Henrique Lima"
        // fica sem documentos para demonstrar o bloqueio e o painel de pendências.
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var (pessoa, tipos) in new[]
        {
            (locatarioComDocs, new[] { DocumentoTipo.RG, DocumentoTipo.CPF, DocumentoTipo.ComprovanteResidencia, DocumentoTipo.ComprovanteRenda }),
            (fiador, new[] { DocumentoTipo.RG, DocumentoTipo.CPF, DocumentoTipo.ComprovanteResidencia, DocumentoTipo.ComprovanteRenda })
        })
        {
            foreach (var tipo in tipos)
            {
                var validade = tipo == DocumentoTipo.ComprovanteResidencia || tipo == DocumentoTipo.ComprovanteRenda
                    ? hoje.AddMonths(2)
                    : (DateOnly?)null;

                await AdicionarDocumentoDemoAsync(db, storage, pessoa, tipo, validade, admin.Id);
            }
        }

        // -------------------------------------------------------------- imóveis
        var imovel1 = new Imovel
        {
            Codigo = "IM-00001", TipoImovel = TipoImovel.Apartamento, Status = StatusImovel.Disponivel,
            ProprietarioId = proprietario1.Id,
            Logradouro = "Rua das Acácias", Numero = "123", Complemento = "Apto 42, bloco B",
            Bairro = "Vila Mariana", Cidade = "São Paulo", Uf = "SP", Cep = "04103-000",
            CondominioNome = "Edifínio Primavera",
            Quartos = 2, Banheiros = 2, Vagas = 1, AreaUtil = 72m, AreaTotal = 82m,
            ValorAluguel = 2500m, ValorCondominio = 450m, ValorIptu = 120m, TaxaAdministracaoPercentual = 10m,
            Descricao = "Apartamento reformado, sala ampla, cozinha com armários planejados e área de serviço independente."
        };
        var imovel2 = new Imovel
        {
            Codigo = "IM-00002", TipoImovel = TipoImovel.Casa, Status = StatusImovel.Disponivel,
            ProprietarioId = proprietario2.Id,
            Logradouro = "Av. Atlântica", Numero = "456", Bairro = "Jardins", Cidade = "São Paulo", Uf = "SP",
            Cep = "01410-000", Quartos = 3, Banheiros = 3, Vagas = 2, AreaUtil = 180m, AreaTotal = 320m,
            Finalidade = FinalidadeImovel.Ambas,
            ValorAluguel = 4200m, ValorVenda = 2150000m, ValorCondominio = 0m, ValorIptu = 350m,
            TaxaAdministracaoPercentual = 8m,
            Descricao = "Casa térrea com quintal amplo, churrasqueira e depósito externo.",
            AnuncioTitulo = "Casa ampla nos Jardins com quintal e churrasqueira",
            AnuncioDescricao = "Excelente casa térrea nos Jardins: 3 dormitórios, quintal amplo com churrasqueira, depósito externo e 2 vagas. Pronta para morar. Aceita locação ou venda.",
            PublicarZapVivaReal = true,
            PublicarSite = true
        };
        var imovel3 = new Imovel
        {
            Codigo = "IM-00003", TipoImovel = TipoImovel.SalaComercial, Status = StatusImovel.Disponivel,
            ProprietarioId = proprietario2.Id,
            Logradouro = "Rua Comendador Antônio", Numero = "789", Complemento = "Conj. 1203",
            Bairro = "Centro", Cidade = "São Paulo", Uf = "SP", Cep = "01008-000",
            CondominioNome = "Ed. Comercial Central",
            Quartos = 0, Banheiros = 1, Vagas = 1, AreaUtil = 35m, AreaTotal = 38m,
            Finalidade = FinalidadeImovel.Venda,
            ValorAluguel = 0m, ValorVenda = 450000m, ValorCondominio = 300m, ValorIptu = 90m,
            TaxaAdministracaoPercentual = 10m,
            Descricao = "Sala comercial equipada com ar-condicionado e cabeamento estruturado.",
            AnuncioTitulo = "Sala comercial reformada no Centro — ótimo pé na porta",
            PublicarOlx = true
        };
        db.Imoveis.AddRange(imovel1, imovel2, imovel3);
        await db.SaveChangesAsync();

        // -------------------------------------------------------------- contrato demonstração (ativo)
        var inicio = hoje.AddMonths(-2);
        inicio = new DateOnly(inicio.Year, inicio.Month, 5);
        var fim = inicio.AddMonths(12).AddDays(-1);

        var createDto = new CreateContratoDto(
            ImovelId: imovel1.Id,
            DataInicio: inicio, DataFim: fim, DiaVencimento: 10,
            ValorAluguel: 2500m, ValorCondominio: 450m, ValorIptu: 120m,
            TaxaAdministracaoPercentual: 10m,
            Garantia: GarantiaTipo.Fiador, ValorCaucao: null, SeguroFiancaNome: null,
            IndiceReajuste: IndiceReajuste.IGPM, PercentualReajusteFixo: null,
            MultaRescisoriaAluguais: 3,
            Partes: new List<CreateParteDto>
            {
                new(locatarioComDocs.Id, PartePapel.Locatario),
                new(fiador.Id, PartePapel.Fiador)
            },
            ClausulaIds: clausulas.Select(c => c.Id).ToList(),
            ClausulasExtras: null,
            Observacoes: "Contrato de demonstração criado pelo seed inicial."
        );

        var contrato = new Contrato
        {
            Numero = $"CT-{hoje.Year}-0001",
            ImovelId = imovel1.Id,
            DataInicio = createDto.DataInicio,
            DataFim = createDto.DataFim,
            DiaVencimento = createDto.DiaVencimento,
            ValorAluguel = createDto.ValorAluguel,
            ValorCondominio = createDto.ValorCondominio!.Value,
            ValorIptu = createDto.ValorIptu!.Value,
            TaxaAdministracaoPercentual = createDto.TaxaAdministracaoPercentual,
            Garantia = createDto.Garantia,
            IndiceReajuste = createDto.IndiceReajuste,
            MultaRescisoriaAluguais = createDto.MultaRescisoriaAluguais,
            ClausulasTexto = ContratoService.ComporClausulas(createDto, imovel1, clausulas),
            Observacoes = createDto.Observacoes,
            Status = ContratoStatus.Ativo,
            Partes = createDto.Partes.Select(p => new ContratoParte { PessoaId = p.PessoaId, Papel = p.Papel }).ToList()
        };
        contrato.Mensalidades = ContratoService.GerarMensalidades(contrato);
        imovel1.Status = StatusImovel.Locado;

        // 1ª mensalidade paga, 2ª atrasada (demonstração do financeiro).
        var ordenadas = contrato.Mensalidades.OrderBy(m => m.Competencia).ToList();
        if (ordenadas.Count >= 2)
        {
            var paga = ordenadas[0];
            paga.Status = MensalidadeStatus.Pago;
            paga.DataPagamento = paga.Vencimento;
            paga.ValorPago = paga.ValorTotal;
            paga.FormaPagamento = FormaPagamento.Pix;
            paga.BaixadoPorId = financeiro.Id;

            var atrasada = ordenadas[1];
            atrasada.Status = MensalidadeStatus.Atrasado;
        }

        db.Contratos.Add(contrato);
        await db.SaveChangesAsync();
    }

    private static async Task AdicionarDocumentoDemoAsync(
        AppDbContext db, IFileStorage storage, Pessoa pessoa, DocumentoTipo tipo, DateOnly? validade, int adminId)
    {
        var rotulo = DocumentoService.Rotulo(tipo);
        var bytes = PlaceholderPdf(rotulo, pessoa.Nome);
        await using var stream = new MemoryStream(bytes);
        var key = await storage.SaveAsync($"documentos/{pessoa.Id}", $"{rotulo}.pdf", stream, "application/pdf");

        db.Documentos.Add(new Documento
        {
            PessoaId = pessoa.Id,
            Tipo = tipo,
            NomeArquivoOriginal = $"{rotulo}.pdf",
            StorageKey = key,
            ContentType = "application/pdf",
            TamanhoBytes = bytes.Length,
            Status = DocumentoStatus.Aprovado,
            ObservacaoAnalise = "Documento de demonstração aprovado pelo seed.",
            Validade = validade,
            EnviadoEm = DateTime.UtcNow,
            AnalisadoEm = DateTime.UtcNow,
            AnalisadoPorId = adminId
        });
    }

    /// <summary>PDF de demonstração gerado em memória para os documentos do seed.</summary>
    private static byte[] PlaceholderPdf(string titulo, string nome)
    {
        PdfSetup.Inicializar();
        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(2, Unit.Centimetre);
            page.Content().AlignCenter().AlignMiddle().Column(col =>
            {
                col.Spacing(10);
                col.Item().Text("DOCUMENTO DE DEMONSTRAÇÃO").Bold().FontSize(14);
                col.Item().Text(titulo);
                col.Item().Text(nome);
                col.Item().Text("Arquivo gerado pelo seed — substitua pelo documento real via upload.")
                    .FontColor(Colors.Red.Darken2).FontSize(9);
            });
        })).GeneratePdf();
    }
}
