using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class ExceptionMiddlewareTests
{
    [Fact]
    public async Task BodyTooLarge_MapsTo413ProblemDetails()
    {
        var middleware = new ExceptionMiddleware(
            _ => throw new BadHttpRequestException("Request body too large.", 413),
            NullLogger<ExceptionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(413, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("\"status\":413", json);
    }
}
