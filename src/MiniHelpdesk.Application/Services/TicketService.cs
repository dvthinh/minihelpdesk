using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.Services;

public class TicketService(
    ITicketRepository ticketRepository,
    ICategoryRepository categoryRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    ILogger<TicketService> logger) : ITicketService
{
    public Task<PagedResult<TicketDto>> SearchAsync(
        TicketSearchRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateTicketSearch(request);

        var normalizedRequest = new TicketSearchRequest
        {
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            Keyword = string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword.Trim(),
            Status = request.Status,
            Priority = request.Priority,
            CategoryId = request.CategoryId,
            AssignedUserId = request.AssignedUserId,
            DateFrom = request.DateFrom,
            DateTo = RequestValidator.NormalizeEndDate(request.DateTo),
            OnlyOverdue = request.OnlyOverdue,
            SortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "createdAt" : request.SortBy.Trim(),
            SortDir = string.IsNullOrWhiteSpace(request.SortDir) ? "desc" : request.SortDir.Trim()
        };

        return ticketRepository.SearchAsync(normalizedRequest, currentUser.UserId, currentUser.Role, cancellationToken);
    }

    public async Task<TicketDto> GetByIdAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        var ticket = await GetAuthorizedTicketAsync(id, currentUser, cancellationToken);
        return ticket;
    }

    public async Task<TicketDto> CreateAsync(CreateTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateCreateTicket(request);

        if (request.AssignedUserId.HasValue && !TicketAuthorizationRules.CanAssignTicket(currentUser.Role))
        {
            throw new ForbiddenException("Only administrators can assign tickets during creation.");
        }

        var category = await categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null || !category.IsActive)
        {
            throw new ValidationException("categoryId", "Selected category does not exist or is inactive.");
        }

        if (request.AssignedUserId.HasValue)
        {
            await EnsureValidAssigneeAsync(request.AssignedUserId.Value, cancellationToken);
        }

        var created = await ticketRepository.CreateAsync(
            request.Title.Trim(),
            request.Description.Trim(),
            request.CategoryId,
            currentUser.UserId,
            request.AssignedUserId,
            request.Priority,
            cancellationToken);

        logger.LogInformation("Ticket {TicketCode} created by User ID {UserId}", created.TicketCode, currentUser.UserId);

        if (created.AssignedUserId.HasValue)
        {
            await notificationService.NotifyTicketAssignedAsync(created, currentUser.FullName, cancellationToken);
        }

        return created;
    }

    public async Task<TicketDto> UpdateAsync(long id, UpdateTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateUpdateTicket(request);

        var existing = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (!TicketAuthorizationRules.CanEditTicket(
                currentUser.UserId,
                currentUser.Role,
                existing.CreatedByUserId,
                existing.AssignedUserId,
                existing.Status))
        {
            throw new ForbiddenException("You do not have permission to edit this ticket.");
        }

        if (string.Equals(currentUser.Role, UserRoles.Requester, StringComparison.OrdinalIgnoreCase) &&
            request.Priority != existing.Priority)
        {
            throw new ForbiddenException("Requesters cannot change ticket priority after creation.");
        }

        var category = await categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null || (!category.IsActive && category.Id != existing.CategoryId))
        {
            throw new ValidationException("categoryId", "Selected category does not exist or is inactive.");
        }

        var updated = await ticketRepository.UpdateAsync(
            id,
            request.Title.Trim(),
            request.Description.Trim(),
            request.CategoryId,
            request.Priority,
            currentUser.UserId,
            cancellationToken);

        logger.LogInformation("Ticket {TicketCode} updated by User ID {UserId}", updated.TicketCode, currentUser.UserId);
        return updated;
    }

    public async Task<TicketDto> ChangeStatusAsync(long id, ChangeTicketStatusRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateStatus(request.Status);

        var existing = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (!TicketAuthorizationRules.CanChangeStatus(
                currentUser.UserId,
                currentUser.Role,
                existing.CreatedByUserId,
                existing.AssignedUserId))
        {
            throw new ForbiddenException("You do not have permission to change the status of this ticket.");
        }

        if (existing.Status == TicketStatus.Closed &&
            request.Status == TicketStatus.Open &&
            !string.Equals(currentUser.Role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("Only administrators can reopen a closed ticket.");
        }

        if (!TicketStatusTransitions.CanTransition(existing.Status, request.Status, currentUser.Role))
        {
            throw new ValidationException(
                "status",
                $"Cannot transition ticket status from {existing.Status} to {request.Status}.");
        }

        var updated = await ticketRepository.ChangeStatusAsync(id, request.Status, currentUser.UserId, cancellationToken);
        logger.LogInformation(
            "Ticket {TicketCode} status changed from {OldStatus} to {NewStatus} by User ID {UserId}",
            updated.TicketCode, existing.Status, request.Status, currentUser.UserId);

        return updated;
    }

    public async Task<TicketDto> ChangePriorityAsync(long id, ChangeTicketPriorityRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidatePriority(request.Priority);

        var existing = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (!TicketAuthorizationRules.CanChangePriority(
                currentUser.UserId,
                currentUser.Role,
                existing.CreatedByUserId,
                existing.AssignedUserId))
        {
            throw new ForbiddenException("You do not have permission to change the priority of this ticket.");
        }

        if (existing.Priority == request.Priority)
        {
            return existing;
        }

        var updated = await ticketRepository.ChangePriorityAsync(id, request.Priority, currentUser.UserId, cancellationToken);
        logger.LogInformation(
            "Ticket {TicketCode} priority changed from {OldPriority} to {NewPriority} by User ID {UserId}",
            updated.TicketCode, existing.Priority, request.Priority, currentUser.UserId);

        return updated;
    }

    public async Task<TicketDto> AssignAsync(long id, AssignTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        if (!TicketAuthorizationRules.CanAssignTicket(currentUser.Role))
        {
            throw new ForbiddenException("Only administrators can assign tickets.");
        }

        var existing = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (request.AssignedUserId.HasValue)
        {
            await EnsureValidAssigneeAsync(request.AssignedUserId.Value, cancellationToken);
        }

        var updated = await ticketRepository.AssignAsync(id, request.AssignedUserId, currentUser.UserId, cancellationToken);
        logger.LogInformation(
            "Ticket {TicketCode} assigned to User ID {AssignedUserId} by User ID {UserId}",
            existing.TicketCode, request.AssignedUserId, currentUser.UserId);

        if (updated.AssignedUserId.HasValue && updated.AssignedUserId != existing.AssignedUserId)
        {
            await notificationService.NotifyTicketAssignedAsync(updated, currentUser.FullName, cancellationToken);
        }

        return updated;
    }

    public async Task<IReadOnlyList<TicketHistoryDto>> GetHistoryAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        await GetAuthorizedTicketAsync(id, currentUser, cancellationToken);
        return await ticketRepository.GetHistoryAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<TicketCommentDto>> GetCommentsAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        await GetAuthorizedTicketAsync(id, currentUser, cancellationToken);
        return await ticketRepository.GetCommentsAsync(id, cancellationToken);
    }

    public async Task<TicketCommentDto> AddCommentAsync(long id, AddCommentRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateComment(request);

        var ticket = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (!TicketAuthorizationRules.CanCommentOnTicket(
                currentUser.UserId,
                currentUser.Role,
                ticket.CreatedByUserId,
                ticket.AssignedUserId))
        {
            throw new ForbiddenException("You do not have permission to comment on this ticket.");
        }

        var comment = await ticketRepository.AddCommentAsync(
            id,
            currentUser.UserId,
            request.Content.Trim(),
            request.ParentCommentId,
            cancellationToken);
        logger.LogInformation("Comment added to Ticket {TicketCode} by User ID {UserId}", ticket.TicketCode, currentUser.UserId);

        await notificationService.NotifyCommentAddedAsync(ticket, comment, cancellationToken);
        return comment;
    }

    private async Task<TicketDto> GetAuthorizedTicketAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken)
    {
        var ticket = await ticketRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {id} was not found.");

        if (!TicketAuthorizationRules.CanViewTicket(
                currentUser.UserId,
                currentUser.Role,
                ticket.CreatedByUserId,
                ticket.AssignedUserId))
        {
            throw new ForbiddenException("You do not have permission to access this ticket.");
        }

        return ticket;
    }

    private async Task EnsureValidAssigneeAsync(int assignedUserId, CancellationToken cancellationToken)
    {
        var assignee = await userRepository.GetByIdAsync(assignedUserId, cancellationToken);
        if (assignee is null || !assignee.IsActive ||
            (!string.Equals(assignee.Role, UserRoles.Agent, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(assignee.Role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ValidationException("assignedUserId", "Assigned user must be an active Admin or Agent.");
        }
    }
}
