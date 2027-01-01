using System.Security.Cryptography;
using System.Text;

namespace Club.Common.Extensions;

public sealed class JobMasterBasicAuthMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/jm-dashboard"))
        {
            await next(context);
            return;
        }

        var username = configuration["JobMaster:Dashboard:Username"];
        var password = configuration["JobMaster:Dashboard:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var authorization = context.Request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var supplied = Convert.FromBase64String(authorization[6..].Trim());
                var expected = Encoding.UTF8.GetBytes($"{username}:{password}");
                var suppliedHash = SHA256.HashData(supplied);
                var expectedHash = SHA256.HashData(expected);
                if (CryptographicOperations.FixedTimeEquals(suppliedHash, expectedHash))
                {
                    await next(context);
                    return;
                }
            }
            catch (FormatException) { }
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Basic realm=\"JobMaster\", charset=\"UTF-8\"";
    }
}
