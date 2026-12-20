using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Resources;
using RestaurantPOS.Domain.Common;

namespace RestaurantPOS.Api.Middleware;

/// <summary>Convierte excepciones en respuestas ProblemDetails localizadas (es/en).</summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IStringLocalizer<Messages> localizer,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException validation => BuildValidation(validation),
            DomainException e => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = localizer[e.MessageKey, [.. e.Args]]
            },
            UnauthorizedException e => Build(StatusCodes.Status401Unauthorized, e),
            NotFoundException e => Build(StatusCodes.Status404NotFound, e),
            ConflictException e => Build(StatusCodes.Status409Conflict, e),
            ForbiddenException e => Build(StatusCodes.Status403Forbidden, e),
            _ => null
        };

        if (problem is null)
        {
            LogUnexpected(logger, exception);
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = localizer["Error.Unexpected"]
            };
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private ProblemDetails Build(int status, AppException exception) => new()
    {
        Status = status,
        Title = localizer[exception.MessageKey, [.. exception.Args]]
    };

    private ProblemDetails BuildValidation(ValidationException exception)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = localizer["Error.Validation"]
        };
        problem.Extensions["errors"] = exception.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        return problem;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnexpected(ILogger logger, Exception exception);
}


