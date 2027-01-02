namespace Club.Common.Config;

public class PaymentConfig
{
    public const string Key = "Payment";

    /// <summary>Public frontend origin used for shopper redirects after payment results.</summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";

    /// <summary>
    /// Public origin that serves <c>/payment/result/*</c> and <c>/payment/form/*</c>. Defaults to the
    /// local API origin; production sets this to the public app origin exposed through the proxy.
    /// </summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:5000";

    public string FrontendUrl(string relativePath) => Combine(FrontendBaseUrl, relativePath);

    public string PublicUrl(string relativePath) => Combine(PublicBaseUrl, relativePath);

    private static string Combine(string baseUrl, string relativePath) => $"{baseUrl.TrimEnd('/')}/{relativePath.TrimStart('/')}";
}
