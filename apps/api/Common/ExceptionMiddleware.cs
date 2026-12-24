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
            // Kestrel body-size/format failures (413, 400) must not fall through as 500.
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = "application/problem+json";
            var title = ex.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "Requisição excede o limite de tamanho."
                : "Requisição inválida.";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = title,
                Detail = title
            }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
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
