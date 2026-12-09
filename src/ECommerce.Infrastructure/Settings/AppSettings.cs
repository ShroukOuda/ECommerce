namespace ECommerce.Infrastructure.Settings
{
    public class AppSettings
    {
        public const string SectionName = "AppSettings";
        public string AppBaseUrl { get; set; } = string.Empty;
        // Public URL of the SmartHub frontend. Used for links in emails (e.g. /user/verify-email).
        // Env var on the host: AppSettings__FrontendBaseUrl
        public string FrontendBaseUrl { get; set; } = "http://localhost:4200";
    }
}
