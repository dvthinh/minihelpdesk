namespace MiniHelpdesk.Domain.Enums;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Agent = "Agent";
    public const string Requester = "Requester";

    public static readonly string[] All = [Admin, Agent, Requester];

    public static bool IsValid(string? role)
    {
        return !string.IsNullOrWhiteSpace(role) &&
               All.Any(r => string.Equals(r, role.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static string Normalize(string role)
    {
        return All.First(r => string.Equals(r, role.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
