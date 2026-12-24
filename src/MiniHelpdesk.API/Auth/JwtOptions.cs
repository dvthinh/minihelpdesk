namespace MiniHelpdesk.API.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "MiniHelpdesk.API";
    public string Audience { get; set; } = "MiniHelpdesk.Client";
    public int ExpirationMinutes { get; set; } = 120;
    public string CookieName { get; set; } = "mh_access_token";
}
