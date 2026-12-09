using ECommerce.Application.Interfaces.Email;
using ECommerce.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Services.Email;

public class UrlBuilder : IUrlBuilder
{
    private readonly AppSettings _appSettings;
 
    public UrlBuilder(IOptions<AppSettings> appSettings)
        => _appSettings = appSettings.Value;
 
    public string EmailConfirmation(string email, string rawToken) =>
        BuildFrontend("/user/verify-email",
            ("email", email),
            ("token", rawToken));
 
    public string PasswordReset(string email, string rawToken) =>
        Build("/api/Authentication/reset-password",
            ("email", email),
            ("token", rawToken));
 
    public string OrderDetails(string orderId) =>
        Build($"/orders/{Uri.EscapeDataString(orderId)}");
 
    public string RevokeAllSessions() =>
        Build("/api/Authentication/logout-all");
 
    public string ProductList() =>
        Build("/products");
 
 
    private string BuildFrontend(string path, params (string key, string value)[] query)
    {
        var frontend = string.IsNullOrWhiteSpace(_appSettings.FrontendBaseUrl)
            ? _appSettings.AppBaseUrl
            : _appSettings.FrontendBaseUrl;
        return Compose(frontend, path, query);
    }

    private string Build(string path, params (string key, string value)[] query)
        => Compose(_appSettings.AppBaseUrl, path, query);

    private static string Compose(string rawBase, string path, (string key, string value)[] query)
    {
        var baseUrl = rawBase.TrimEnd('/');
        if (query.Length == 0) return $"{baseUrl}{path}";
 
        var qs = string.Join("&",
            query.Select(q =>
                $"{Uri.EscapeDataString(q.key)}={Uri.EscapeDataString(q.value)}"));
 
        return $"{baseUrl}{path}?{qs}";
    }
}
