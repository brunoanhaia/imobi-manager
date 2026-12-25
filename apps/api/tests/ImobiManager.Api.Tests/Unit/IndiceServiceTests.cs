using System.Globalization;
using System.Net;
using System.Text;
using ImobiManager.Api.Common;
using ImobiManager.Api.Indices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>B7 — composição do IPCA e parse da API v3 do IBGE.</summary>
public class IndiceServiceTests
{
    [Fact]
    public void Acumular_ComposicaoDeDozeVariacoes()
    {
        // 12 meses de 0,50%: Π(1,005) ≈ 6,17%
        var acumulado = IndiceService.Acumular(Enumerable.Repeat(0.5m, 12));
        Assert.Equal(6.17m, acumulado);
    }

    [Fact]
    public void Acumular_VariacaoUnicaEhElaMesma()
    {
        Assert.Equal(0.24m, IndiceService.Acumular(new[] { 0.24m }));
    }

    [Fact]
    public void Acumular_Deflacao_ContaNegativo()
    {
        // 12 meses de -0,10%: Π(0,999) ≈ -1,19%
        var acumulado = IndiceService.Acumular(Enumerable.Repeat(-0.1m, 12));
        Assert.Equal(-1.19m, acumulado);
    }

    [Fact]
    public void ParsearIbgeV3_ExtraiDozePeriodosEmOrdemDescrescente()
    {
        // Amostra no formato da API v3 (tabela 1737, série 433) com 12 períodos.
        var periodos = Enumerable.Range(0, 12).Select(i =>
        {
            var mes = 12 - i; // 202612, 202611, ..., 202601
            var chave = $"2026{mes:00}";
            var valor = (0.2m + i * 0.01m).ToString("0.00");
            return $$"""
                { "periodo": { "id": "{{chave}}" }, "resultados": [ { "serie": { "{{chave}}": "{{valor}}" } } ] }
                """;
        });

        var amostra = $$"""
            [ { "id": "433", "periodos": [ {{string.Join(",\n    ", periodos)}} ] } ]
            """;

        var variacoes = IndiceService.ParsearIbgeV3(amostra);

        Assert.Equal(12, variacoes.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), variacoes[0].Referencia);
        Assert.Equal(new DateOnly(2026, 1, 1), variacoes[^1].Referencia);
        Assert.Equal(0.20m, variacoes[0].Variacao);
        Assert.Equal(0.31m, variacoes[^1].Variacao);
    }

    [Fact]
    public void ParsearIbgeV3_IgnoraPeriodosInvalidosEFaltantes()
    {
        var amostra = """
            [ { "id": "433", "periodos": [
              { "periodo": { "id": "202611" }, "resultados": [ { "serie": { "202611": "0.24" } } ] },
              { "periodo": { "id": "202611" }, "resultados": [ { "serie": { "202611": "0.24" } } ] },
              { "periodo": { "id": "202610" }, "resultados": [ { "serie": { "202610": "..." } } ] },
              { "periodo": { "id": "lixo" }, "resultados": [ { "serie": { "lixo": "1" } } ] }
            ] } ]
            """;

        var variacoes = IndiceService.ParsearIbgeV3(amostra);

        Assert.Single(variacoes);
        Assert.Equal(new DateOnly(2026, 11, 1), variacoes[0].Referencia);
        Assert.Equal(0.24m, variacoes[0].Variacao);
    }

    [Theory]
    [InlineData("http://servicodados.ibge.gov.br/api/v3/agregados/1737")]
    [InlineData("https://evil.example/api/v3/agregados/1737")]
    [InlineData("not-a-url")]
    public async Task ObterIpcaAcumulado_RejeitaUrlInseguraOuForaDoIbge(string url)
    {
        var handler = new StubHandler(_ => Task.FromResult(JsonResponse(SampleJson())));
        var service = CreateService(handler, url: url);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.ObterIpcaAcumuladoAsync());

        Assert.Equal(503, ex.StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ObterIpcaAcumulado_UsaUrlPadraoDoIbge()
    {
        Uri? requested = null;
        var handler = new StubHandler(request =>
        {
            requested = request.RequestUri;
            return Task.FromResult(JsonResponse(SampleJson()));
        });
        var service = CreateService(handler);

        var result = await service.ObterIpcaAcumuladoAsync();

        Assert.Equal(6.17m, result.Percentual);
        Assert.Equal("https", requested?.Scheme);
        Assert.Equal("servicodados.ibge.gov.br", requested?.Host);
    }

    [Fact]
    public async Task ObterIpcaAcumulado_RejeitaRespostaAcimaDoLimite()
    {
        var oversized = SampleJson() + new string(' ', 1_000_001);
        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(oversized, Encoding.UTF8, "application/json"),
        }));
        var service = CreateService(handler);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.ObterIpcaAcumuladoAsync());

        Assert.Equal(503, ex.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ObterIpcaAcumulado_RejeitaRespostaAcimaDoLimiteSemContentLength()
    {
        var oversized = SampleJson() + new string(' ', 1_000_001);
        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ChunkedContent(oversized),
        }));
        var service = CreateService(handler);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.ObterIpcaAcumuladoAsync());

        Assert.Equal(503, ex.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ObterIpcaAcumulado_ChamadasConcorrentesFazemUmaUnicaRequisicao()
    {
        var handler = new StubHandler(async _ =>
        {
            await Task.Delay(100);
            return JsonResponse(SampleJson());
        });
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000 });
        var first = CreateService(handler, cache);
        var second = CreateService(handler, cache);

        var results = await Task.WhenAll(
            first.ObterIpcaAcumuladoAsync(),
            second.ObterIpcaAcumuladoAsync());

        Assert.Equal(1, handler.Calls);
        Assert.Equal(6.17m, results[0].Percentual);
        Assert.Equal(results[0].Percentual, results[1].Percentual);
    }

    [Fact]
    public async Task ObterIpcaAcumulado_CompartilhaFalhaEntreChamadasConcorrentes()
    {
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fail = true;
        var handler = new StubHandler(async _ =>
        {
            if (fail)
            {
                await release.Task;
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }
            return JsonResponse(SampleJson());
        });
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000 });
        var first = CreateService(handler, cache);
        var second = CreateService(handler, cache);

        var firstCall = first.ObterIpcaAcumuladoAsync();
        var secondCall = second.ObterIpcaAcumuladoAsync();
        Assert.Equal(1, handler.Calls);
        release.SetResult(true);

        var firstError = await Assert.ThrowsAsync<AppException>(() => firstCall);
        var secondError = await Assert.ThrowsAsync<AppException>(() => secondCall);
        Assert.Equal(503, firstError.StatusCode);
        Assert.Equal(503, secondError.StatusCode);
        Assert.Equal(1, handler.Calls);

        fail = false;
        var result = await first.ObterIpcaAcumuladoAsync();
        Assert.Equal(6.17m, result.Percentual);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void Untrack_OldWaiterDoesNotRemoveNewRetryTask()
    {
        var stale = new Lazy<Task<IndiceDto>>(() =>
            Task.FromResult(new IndiceDto(1m, "stale", "test")));
        var retry = new Lazy<Task<IndiceDto>>(() =>
            Task.FromResult(new IndiceDto(2m, "retry", "test")));
        IndiceService.InFlight[IndiceService.CacheKey] = retry;
        try
        {
            Assert.False(IndiceService.Untrack(stale));
            Assert.Same(retry, IndiceService.InFlight[IndiceService.CacheKey]);
            Assert.True(IndiceService.Untrack(retry));
            Assert.False(IndiceService.InFlight.ContainsKey(IndiceService.CacheKey));
        }
        finally
        {
            IndiceService.InFlight.TryRemove(IndiceService.CacheKey, out _);
        }
    }

    [Fact]
    public async Task ObterIpcaAcumulado_Redirect_Retorna503()
    {
        var handler = new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found)));
        var service = CreateService(handler);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.ObterIpcaAcumuladoAsync());

        Assert.Equal(503, ex.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    private static IndiceService CreateService(
        HttpMessageHandler handler,
        IMemoryCache? cache = null,
        string? url = null)
    {
        var options = new IndiceOptions();
        if (url is not null) options.IbgeUrl = url;
        return new IndiceService(
            new HttpClient(handler),
            cache ?? new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000 }),
            new StaticOptionsSnapshot<IndiceOptions>(options),
            NullLogger<IndiceService>.Instance);
    }

    private static string SampleJson(decimal variacao = 0.5m)
    {
        var valor = variacao.ToString("0.00", CultureInfo.InvariantCulture);
        var periodos = Enumerable.Range(0, 12).Select(i =>
        {
            var chave = $"2026{12 - i:00}";
            return $$"""
                { "periodo": { "id": "{{chave}}" }, "resultados": [ { "serie": { "{{chave}}": "{{valor}}" } } ] }
                """;
        });
        return $$"""
            [ { "id": "433", "periodos": [ {{string.Join(",\n", periodos)}} ] } ]
            """;
    }

    private static HttpResponseMessage JsonResponse(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Calls;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            await Task.Yield();
            return await respond(request);
        }
    }

    private sealed class ChunkedContent(string text) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return stream.WriteAsync(bytes, 0, bytes.Length);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class StaticOptionsSnapshot<T>(T value) : IOptionsSnapshot<T> where T : class
    {
        public T Value => value;
        public T Get(string? name) => value;
    }
}
