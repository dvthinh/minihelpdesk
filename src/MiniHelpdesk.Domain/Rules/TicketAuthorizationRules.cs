using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Domain.Rules;

public static class TicketAuthorizationRules
{
    public static bool CanViewTicket(int userId, string role, int createdByUserId, int? assignedUserId)
    {
        if (string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(role, UserRoles.Agent, StringComparison.OrdinalIgnoreCase))
        {
            return assignedUserId == userId || assignedUserId is null || createdByUserId == userId;
        }

        if (string.Equals(role, UserRoles.Requester, StringComparison.OrdinalIgnoreCase))
        {
            return createdByUserId == userId;
        }

        return false;
    }

    public static bool CanEditTicket(int userId, string role, int createdByUserId, int? assignedUserId, TicketStatus currentStatus)
    {
        if (string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (currentStatus == TicketStatus.Closed)
        {
            return false;
        }

        if (string.Equals(role, UserRoles.Agent, StringComparison.OrdinalIgnoreCase))
        {
            return CanViewTicket(userId, role, createdByUserId, assignedUserId);
        }

        if (string.Equals(role, UserRoles.Requester, StringComparison.OrdinalIgnoreCase))
        {
            return createdByUserId == userId && currentStatus == TicketStatus.Open;
        }

        return false;
    }

    public static bool CanChangeStatus(int userId, string role, int createdByUserId, int? assignedUserId)
    {
        if (string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(role, UserRoles.Agent, StringComparison.OrdinalIgnoreCase))
        {
            return CanViewTicket(userId, role, createdByUserId, assignedUserId);
        }

        return false;
    }

    public static bool CanChangePriority(int userId, string role, int createdByUserId, int? assignedUserId)
    {
        return CanChangeStatus(userId, role, createdByUserId, assignedUserId);
    }

    public static bool CanAssignTicket(string role)
    {
        return string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanCommentOnTicket(int userId, string role, int createdByUserId, int? assignedUserId)
    {
        return CanViewTicket(userId, role, createdByUserId, assignedUserId);
    }

    public static bool CanManageCategories(string role)
    {
        return string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanManageUsers(string role)
    {
        return string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanViewReports(string role)
    {
        return string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);
    }
}
