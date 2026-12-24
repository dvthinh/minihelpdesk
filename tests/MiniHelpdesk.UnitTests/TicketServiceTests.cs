using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Services;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using Moq;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class TicketServiceTests
{
    private readonly Mock<ITicketRepository> _ticketRepo = new();
    private readonly Mock<ICategoryRepository> _categoryRepo = new();
    private readonly Mock<IUserRepository> _userRepo = new();
    private readonly Mock<INotificationService> _notificationService = new();
    private readonly TicketService _sut;

    public TicketServiceTests()
    {
        _sut = new TicketService(
            _ticketRepo.Object,
            _categoryRepo.Object,
            _userRepo.Object,
            _notificationService.Object,
            NullLogger<TicketService>.Instance);
    }

    [Fact]
    public async Task CreateAsync_WhenRequesterTriesToAssignTicket_ThrowsForbiddenException()
    {
        var requester = new CurrentUserContext(4, "req@minihelpdesk.local", "Requester", UserRoles.Requester);
        var request = new CreateTicketRequest
        {
            Title = "Cannot access payroll portal",
            Description = "Receiving HTTP 403 when opening payroll.",
            CategoryId = 1,
            Priority = TicketPriority.Normal,
            AssignedUserId = 2
        };

        var act = () => _sut.CreateAsync(request, requester);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task CreateAsync_WhenCategoryIsInactive_ThrowsValidationException()
    {
        var requester = new CurrentUserContext(4, "req@minihelpdesk.local", "Requester", UserRoles.Requester);
        _categoryRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Category { Id = 1, Name = "Archived", IsActive = false });

        var request = new CreateTicketRequest
        {
            Title = "Archived category ticket",
            Description = "Trying to submit under an inactive category.",
            CategoryId = 1,
            Priority = TicketPriority.Normal
        };

        var act = () => _sut.CreateAsync(request, requester);
        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_CallsRepositoryAndReturnsTicket()
    {
        var requester = new CurrentUserContext(4, "req@minihelpdesk.local", "Requester", UserRoles.Requester);
        _categoryRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Category { Id = 1, Name = "Technical Support", IsActive = true });

        var expected = new TicketDto
        {
            Id = 100,
            TicketCode = "HD-2026-000031",
            Title = "Email client sync error",
            Description = "Outlook fails to sync inbox after password rotation.",
            CategoryId = 1,
            CategoryName = "Technical Support",
            CreatedByUserId = 4,
            Priority = TicketPriority.High,
            Status = TicketStatus.Open
        };

        _ticketRepo.Setup(r => r.CreateAsync(
                "Email client sync error",
                "Outlook fails to sync inbox after password rotation.",
                1,
                4,
                null,
                TicketPriority.High,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.CreateAsync(new CreateTicketRequest
        {
            Title = "  Email client sync error  ",
            Description = "  Outlook fails to sync inbox after password rotation.  ",
            CategoryId = 1,
            Priority = TicketPriority.High
        }, requester);

        result.TicketCode.Should().Be("HD-2026-000031");
        result.Status.Should().Be(TicketStatus.Open);
    }

    [Fact]
    public async Task GetByIdAsync_WhenRequesterViewsAnotherUsersTicket_ThrowsForbiddenException()
    {
        var requester = new CurrentUserContext(4, "req@minihelpdesk.local", "Requester", UserRoles.Requester);
        _ticketRepo.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketDto { Id = 5, CreatedByUserId = 99, AssignedUserId = 2 });

        var act = () => _sut.GetByIdAsync(5, requester);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task ChangeStatusAsync_WhenAgentAttemptsToReopenClosedTicket_ThrowsForbiddenException()
    {
        var agent = new CurrentUserContext(2, "agent@minihelpdesk.local", "Agent", UserRoles.Agent);
        _ticketRepo.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketDto
            {
                Id = 10,
                CreatedByUserId = 4,
                AssignedUserId = 2,
                Status = TicketStatus.Closed
            });

        var act = () => _sut.ChangeStatusAsync(10, new ChangeTicketStatusRequest { Status = TicketStatus.Open }, agent);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AssignAsync_WhenAssigneeIsRequester_ThrowsValidationException()
    {
        var admin = new CurrentUserContext(1, "admin@minihelpdesk.local", "Admin", UserRoles.Admin);
        _ticketRepo.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketDto { Id = 10, TicketCode = "HD-2026-000010", CreatedByUserId = 4 });
        _userRepo.Setup(r => r.GetByIdAsync(4, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 4, FullName = "Req", Role = UserRoles.Requester, IsActive = true });

        var act = () => _sut.AssignAsync(10, new AssignTicketRequest { AssignedUserId = 4 }, admin);
        await act.Should().ThrowAsync<ValidationException>();
    }
}
