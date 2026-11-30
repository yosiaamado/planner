using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Planner.Domain.Common;

namespace Planner.Api.Http;

public static class ProblemWriter
{
    public const string RetryAfterKey = "retryAfterSeconds";

    public static Task WriteAsync(HttpContext context, DomainException ex) =>
        WriteAsync(context, ex.Code, ex.Message, ex.Extensions);

    public static async Task WriteAsync(
        HttpContext context, string code, string detail, IReadOnlyDictionary<string, object?>? extensions = null)
    {
        var (status, title) = ErrorCatalog.Get(code);
        var body = new Dictionary<string, object?>
        {
            ["type"] = $"/errors/{code.ToLowerInvariant().Replace('_', '-')}",
            ["title"] = title,
            ["status"] = status,
            ["detail"] = detail,
            ["instance"] = context.Request.Path.Value,
            ["code"] = code,
            ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier,
        };

        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
            {
                body[key] = value;
            }

            if (extensions.TryGetValue(RetryAfterKey, out var retry) && retry is int seconds)
            {
                context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            }
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        var json = context.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        await JsonSerializer.SerializeAsync(context.Response.Body, body, json, context.RequestAborted);
    }
}
