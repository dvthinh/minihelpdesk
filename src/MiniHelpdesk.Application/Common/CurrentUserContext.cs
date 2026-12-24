namespace MiniHelpdesk.Application.Common;

public record CurrentUserContext(int UserId, string Email, string FullName, string Role);
