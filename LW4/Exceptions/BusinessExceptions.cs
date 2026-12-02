namespace LW4.Exceptions;

/// <summary>
/// Єдиний підхід до помилок у застосунку: сервіси кидають бізнес-винятки,
/// а ExceptionHandlingMiddleware перетворює їх на HTTP-відповіді (ProblemDetails).
/// </summary>
public abstract class BusinessException : Exception
{
    protected BusinessException(string message) : base(message) { }
    public abstract int StatusCode { get; }
}

/// <summary>400 — некоректні вхідні дані.</summary>
public class BadRequestException : BusinessException
{
    public BadRequestException(string message) : base(message) { }
    public override int StatusCode => StatusCodes.Status400BadRequest;
}

/// <summary>404 — сутність не існує.</summary>
public class NotFoundException : BusinessException
{
    public NotFoundException(string entity, string id) : base($"{entity} з ID={id} не знайдено.") { }
    public override int StatusCode => StatusCodes.Status404NotFound;
}

/// <summary>409 — операція конфліктує зі станом сутності або бізнес-правилом.</summary>
public class ConflictException : BusinessException
{
    public ConflictException(string message) : base(message) { }
    public override int StatusCode => StatusCodes.Status409Conflict;
}

/// <summary>401 — невірні облікові дані / refresh-токен.</summary>
public class UnauthorizedException : BusinessException
{
    public UnauthorizedException(string message) : base(message) { }
    public override int StatusCode => StatusCodes.Status401Unauthorized;
}
