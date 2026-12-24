using System.Text.RegularExpressions;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.DTOs.Users;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.Application.Validation;

public static partial class RequestValidator
{
    public const int MaxPageSize = 100;
    public const int MinPageSize = 1;

    private static readonly HashSet<string> AllowedSortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "createdAt", "updatedAt", "ticketCode", "title", "priority", "status", "slaDueAt"
    };

    public static void ValidateLogin(LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Email))
            errors["email"] = ["Email is required."];
        if (string.IsNullOrWhiteSpace(request.Password))
            errors["password"] = ["Password is required."];

        ThrowIfAny(errors);
    }

    public static void ValidateChangePassword(ChangePasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            errors["currentPassword"] = ["Current password is required."];

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8 || request.NewPassword.Length > 128)
        {
            errors["newPassword"] = ["New password must be between 8 and 128 characters."];
        }
        else
        {
            var hasLetter = request.NewPassword.Any(char.IsLetter);
            var hasDigit = request.NewPassword.Any(char.IsDigit);
            if (!hasLetter || !hasDigit)
            {
                errors["newPassword"] = ["New password must contain at least one letter and one number."];
            }
            else if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            {
                errors["newPassword"] = ["New password must be different from your current password."];
            }
        }

        if (request.ConfirmPassword is not null && !string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            errors["confirmPassword"] = ["Password confirmation does not match the new password."];
        }

        ThrowIfAny(errors);
    }

    public static void ValidatePagination(int pageNumber, int pageSize)
    {
        var errors = new Dictionary<string, string[]>();
        if (pageNumber < 1)
            errors["pageNumber"] = ["PageNumber must be at least 1."];
        if (pageSize < MinPageSize || pageSize > MaxPageSize)
            errors["pageSize"] = [$"PageSize must be between {MinPageSize} and {MaxPageSize}."];

        ThrowIfAny(errors);
    }

    public static void ValidateTicketSearch(TicketSearchRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.PageNumber < 1)
            errors["pageNumber"] = ["PageNumber must be at least 1."];

        if (request.PageSize < MinPageSize || request.PageSize > MaxPageSize)
            errors["pageSize"] = [$"PageSize must be between {MinPageSize} and {MaxPageSize}."];

        if (request.Status.HasValue && !Enum.IsDefined(request.Status.Value))
            errors["status"] = ["Invalid ticket status value."];

        if (request.Priority.HasValue && !Enum.IsDefined(request.Priority.Value))
            errors["priority"] = ["Invalid ticket priority value."];

        if (request.CategoryId.HasValue && request.CategoryId.Value <= 0)
            errors["categoryId"] = ["CategoryId must be a positive integer."];

        if (request.AssignedUserId.HasValue && request.AssignedUserId.Value <= 0)
            errors["assignedUserId"] = ["AssignedUserId must be a positive integer."];

        if (request.DateFrom.HasValue && request.DateTo.HasValue && request.DateFrom.Value > NormalizeEndDate(request.DateTo)!.Value)
            errors["dateRange"] = ["DateFrom cannot be later than DateTo."];

        if (!string.IsNullOrWhiteSpace(request.SortBy) && !AllowedSortColumns.Contains(request.SortBy.Trim()))
            errors["sortBy"] = ["Unsupported sort column."];

        if (!string.IsNullOrWhiteSpace(request.SortDir) &&
            !string.Equals(request.SortDir.Trim(), "asc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.SortDir.Trim(), "desc", StringComparison.OrdinalIgnoreCase))
            errors["sortDir"] = ["SortDir must be 'asc' or 'desc'."];

        ThrowIfAny(errors);
    }

    public static void ValidateCreateTicket(CreateTicketRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Title))
            errors["title"] = ["Title is required."];
        else if (request.Title.Trim().Length < 3 || request.Title.Trim().Length > 200)
            errors["title"] = ["Title must be between 3 and 200 characters."];

        if (string.IsNullOrWhiteSpace(request.Description))
            errors["description"] = ["Description is required."];
        else if (request.Description.Trim().Length < 5 || request.Description.Trim().Length > 10000)
            errors["description"] = ["Description must be between 5 and 10000 characters."];

        if (request.CategoryId <= 0)
            errors["categoryId"] = ["A valid category is required."];

        if (!Enum.IsDefined(request.Priority))
            errors["priority"] = ["Priority must be Low, Normal, High, or Urgent."];

        if (request.AssignedUserId.HasValue && request.AssignedUserId.Value <= 0)
            errors["assignedUserId"] = ["AssignedUserId must be a positive integer."];

        ThrowIfAny(errors);
    }

    public static void ValidateUpdateTicket(UpdateTicketRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Title))
            errors["title"] = ["Title is required."];
        else if (request.Title.Trim().Length < 3 || request.Title.Trim().Length > 200)
            errors["title"] = ["Title must be between 3 and 200 characters."];

        if (string.IsNullOrWhiteSpace(request.Description))
            errors["description"] = ["Description is required."];
        else if (request.Description.Trim().Length < 5 || request.Description.Trim().Length > 10000)
            errors["description"] = ["Description must be between 5 and 10000 characters."];

        if (request.CategoryId <= 0)
            errors["categoryId"] = ["A valid category is required."];

        if (!Enum.IsDefined(request.Priority))
            errors["priority"] = ["Priority must be Low, Normal, High, or Urgent."];

        ThrowIfAny(errors);
    }

    public static void ValidatePriority(TicketPriority priority)
    {
        if (!Enum.IsDefined(priority))
            throw new ValidationException("priority", "Priority must be Low, Normal, High, or Urgent.");
    }

    public static void ValidateStatus(TicketStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ValidationException("status", "Status must be Open, InProgress, Resolved, or Closed.");
    }

    public static void ValidateComment(AddCommentRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Content))
            errors["content"] = ["Comment content is required."];
        else if (request.Content.Trim().Length > 2000)
            errors["content"] = ["Comment content cannot exceed 2000 characters."];

        if (request.ParentCommentId.HasValue && request.ParentCommentId.Value <= 0)
            errors["parentCommentId"] = ["ParentCommentId must be a positive integer."];

        ThrowIfAny(errors);
    }

    public static void ValidateCategory(string? name, string? description)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(name))
            errors["name"] = ["Category name is required."];
        else if (name.Trim().Length < 2 || name.Trim().Length > 100)
            errors["name"] = ["Category name must be between 2 and 100 characters."];

        if (description is not null && description.Trim().Length > 500)
            errors["description"] = ["Description cannot exceed 500 characters."];

        ThrowIfAny(errors);
    }

    public static void ValidateCreateUser(CreateUserRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length < 2 || request.FullName.Trim().Length > 150)
            errors["fullName"] = ["Full name must be between 2 and 150 characters."];

        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 255 || !EmailRegex().IsMatch(request.Email.Trim()))
            errors["email"] = ["A valid email address is required."];

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8 || request.Password.Length > 128)
            errors["password"] = ["Password must be between 8 and 128 characters."];

        if (!UserRoles.IsValid(request.Role))
            errors["role"] = ["Role must be Admin, Agent, or Requester."];

        ThrowIfAny(errors);
    }

    public static void ValidateUpdateUser(UpdateUserRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length < 2 || request.FullName.Trim().Length > 150)
            errors["fullName"] = ["Full name must be between 2 and 150 characters."];

        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 255 || !EmailRegex().IsMatch(request.Email.Trim()))
            errors["email"] = ["A valid email address is required."];

        if (!UserRoles.IsValid(request.Role))
            errors["role"] = ["Role must be Admin, Agent, or Requester."];

        if (!string.IsNullOrEmpty(request.NewPassword) && (request.NewPassword.Length < 8 || request.NewPassword.Length > 128))
            errors["newPassword"] = ["New password must be between 8 and 128 characters."];

        ThrowIfAny(errors);
    }

    public static void ValidateDateRange(ReportFilterRequest filter)
    {
        if (filter.DateFrom.HasValue && filter.DateTo.HasValue &&
            filter.DateFrom.Value > NormalizeEndDate(filter.DateTo)!.Value)
        {
            throw new ValidationException("dateRange", "DateFrom cannot be later than DateTo.");
        }
    }

    public static DateTime? NormalizeEndDate(DateTime? dateTo)
    {
        if (!dateTo.HasValue)
        {
            return null;
        }

        // If caller passed a date without time (00:00:00), include the entire UTC day
        return dateTo.Value.TimeOfDay == TimeSpan.Zero
            ? dateTo.Value.Date.AddDays(1).AddMilliseconds(-1)
            : dateTo.Value;
    }

    private static void ThrowIfAny(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();
}
