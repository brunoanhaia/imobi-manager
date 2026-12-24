using ImobiManager.Api.Controllers.PublicApi;
using ImobiManager.Api.Feeds;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace ImobiManager.Api.Tests.Unit;

public class PublicaTokenFilterTests
{
    private const string SiteToken = "site-token-1234567890";
    private const string FeedsToken = "feeds-token-1234567890";

    private static AuthorizationFilterContext Filtrar(
        PublicaEscopo escopo, string? header = null, string? query = null)
    {
        var req = new DefaultHttpContext().Request;
        if (header != null) req.Headers["X-Api-Token"] = header;
        if (query != null) req.QueryString = new QueryString($"?token={query}");

        var descriptor = new ActionDescriptor
        {
            EndpointMetadata = new List<object> { new PublicaEscopoAttribute(escopo) }
        };
        var actionContext = new ActionContext(req.HttpContext, new RouteData(), descriptor);
        var context = new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());

        var filter = new PublicaTokenFilter(new PublicaOptions { Token = SiteToken, TokenFeeds = FeedsToken });
        filter.OnAuthorization(context);
        return context;
    }

    [Fact]
    public void Site_TokenNoHeader_Autoriza()
    {
        Assert.Null(Filtrar(PublicaEscopo.Site, header: SiteToken).Result);
    }

    [Fact]
    public void Site_SemTokenOuTokenEmQueryString_Retorna401()
    {
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Site).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Site, query: SiteToken).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Site, header: FeedsToken).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Site, header: "errado").Result);
    }

    [Fact]
    public void Feeds_TokenDosFeedsNoHeaderOuNaQuery_Autoriza()
    {
        Assert.Null(Filtrar(PublicaEscopo.Feeds, header: FeedsToken).Result);
        Assert.Null(Filtrar(PublicaEscopo.Feeds, query: FeedsToken).Result);
    }

    [Fact]
    public void Feeds_TokenDoSite_NaoAutoriza()
    {
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Feeds, header: SiteToken).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Feeds, query: SiteToken).Result);
    }

    [Fact]
    public void Qualquer_AceitaSiteNoHeaderEDosFeedsNaQuery_MasNaoSiteNaQuery()
    {
        Assert.Null(Filtrar(PublicaEscopo.Qualquer, header: SiteToken).Result);
        Assert.Null(Filtrar(PublicaEscopo.Qualquer, query: FeedsToken).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Qualquer, query: SiteToken).Result);
        Assert.IsType<UnauthorizedObjectResult>(Filtrar(PublicaEscopo.Qualquer, header: "errado").Result);
    }

    [Fact]
    public void TokenNaoConfigurado_FalhaFechado()
    {
        var req = new DefaultHttpContext().Request;
        req.Headers["X-Api-Token"] = "";
        var context = new AuthorizationFilterContext(
            new ActionContext(req.HttpContext, new RouteData(), new ActionDescriptor()),
            new List<IFilterMetadata>());

        new PublicaTokenFilter(new PublicaOptions()).OnAuthorization(context);

        Assert.IsType<UnauthorizedObjectResult>(context.Result);
    }
}
