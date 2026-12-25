namespace ImobiManager.Api.Common;

/// <summary>Exceção base com status HTTP e dicionário de erros (convertida em ProblemDetails pelo middleware).</summary>
public class AppException(int statusCode, string message, Dictionary<string, object?>? errors = null)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public Dictionary<string, object?>? Errors { get; } = errors;
}

public class ValidationException(string message, Dictionary<string, object?>? errors = null)
    : AppException(400, message, errors);

public class NotFoundException(string message) : AppException(404, message);

public class ConflictException(string message) : AppException(409, message);

public class UnauthorizedException(string message) : AppException(401, message);

public class TooManyRequestsException(string message) : AppException(429, message);
