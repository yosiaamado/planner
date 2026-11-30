using Planner.Domain.Common;

namespace Planner.Api.Http;

public sealed class OriginCheckMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private readonly string _allowed = Normalize(configuration["App:PublicOrigin"])
        ?? throw new InvalidOperationException("App:PublicOrigin belum diatur.");

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsMutating(context.Request.Method) || IsAllowed(context.Request))
        {
            await next(context);
            return;
        }

        await ProblemWriter.WriteAsync(context, ErrorCodes.CsrfRejected, "Asal permintaan tidak diizinkan.");
    }

    private static bool IsMutating(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    private bool IsAllowed(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        if (origin.Length > 0)
        {
            return string.Equals(Normalize(origin), _allowed, StringComparison.Ordinal);
        }

        var referer = request.Headers.Referer.ToString();
        return referer.Length > 0 && string.Equals(Normalize(referer), _allowed, StringComparison.Ordinal);
    }

    private static string? Normalize(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant()
            : null;
}
