using System.Text.Json;
using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace ImobiManager.Api.Common;

/// <summary>Converte AppException em ProblemDetails consistente para o frontend.</summary>
public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = "application/problem+json";
            var problem = new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = ex.Message,
                Detail = ex.Message
            };
            if (ex.Errors is { Count: > 0 })
            {
                problem.Extensions["errors"] = ex.Errors;
            }
            await context.Response.WriteAsync(JsonSerializer.Serialize(problem,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        catch (BadHttpRequestException ex)
        {
            var statusCode = ex.StatusCode == 413 ? 413 : 400;
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                title = statusCode == 413 ? "Requisição muito grande." : "Requisição inválida.",
                status = statusCode
            }));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro não tratado");
            context.Response.StatusCode = 500;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                title = "Ocorreu um erro interno.",
                status = 500
            }));
        }
    }
}

public static class ExceptionMiddlewareExtensions
{
    public static IApplicationBuilder UseAppExceptions(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionMiddleware>();
}
