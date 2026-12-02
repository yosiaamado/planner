using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Planner.Application.Common;
using Planner.Domain.Common;

namespace Planner.Api.Http;

public sealed class ExceptionToProblemDetailsHandler(ILogger<ExceptionToProblemDetailsHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        switch (exception)
        {
            case DomainException domain:
                await ProblemWriter.WriteAsync(httpContext, domain);
                break;
            case NotFoundException notFound:
                await ProblemWriter.WriteAsync(httpContext, ErrorCodes.NotFound, notFound.Message);
                break;
            case UnauthorizedAccessException:
                await ProblemWriter.WriteAsync(httpContext, ErrorCodes.Unauthenticated, "Sesi tidak valid. Silakan masuk kembali.");
                break;
            case ValidationException validation:
                await ProblemWriter.WriteAsync(httpContext, ErrorCodes.ValidationFailed, "Periksa kembali isian Anda.", FieldErrors(validation));
                break;
            case BadHttpRequestException or JsonException:
                await ProblemWriter.WriteAsync(
                    httpContext, ErrorCodes.ValidationFailed, "Format data tidak valid. Periksa kembali isian Anda.",
                    new Dictionary<string, object?> { ["errors"] = new Dictionary<string, string[]>() });
                break;
            default:
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, RequestLogPath.Mask(httpContext.Request.Path.Value));
                await ProblemWriter.WriteAsync(httpContext, ErrorCodes.InternalError, "Terjadi kesalahan pada server. Silakan coba lagi.");
                break;
        }

        return true;
    }

    private static Dictionary<string, object?> FieldErrors(ValidationException validation)
    {
        var errors = validation.Errors
            .GroupBy(e => CamelPath(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
        return new Dictionary<string, object?> { ["errors"] = errors };
    }

    private static string CamelPath(string path) =>
        string.Join('.', path.Split('.').Select(s => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..]));
}
