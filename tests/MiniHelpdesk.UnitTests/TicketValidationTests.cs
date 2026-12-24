using FluentAssertions;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class TicketValidationTests
{
    [Fact]
    public void ValidateCreateTicket_WithValidPayload_DoesNotThrow()
    {
        var request = new CreateTicketRequest
        {
            Title = "VPN connection drops every 15 minutes",
            Description = "When connected to the office VPN from home, the tunnel resets consistently.",
            CategoryId = 1,
            Priority = TicketPriority.High
        };

        var act = () => RequestValidator.ValidateCreateTicket(request);
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("", "Valid description text", 1, TicketPriority.Normal, "title")]
    [InlineData("Hi", "Valid description text", 1, TicketPriority.Normal, "title")]
    [InlineData("Valid title", "", 1, TicketPriority.Normal, "description")]
    [InlineData("Valid title", "1234", 1, TicketPriority.Normal, "description")]
    [InlineData("Valid title", "Valid description text", 0, TicketPriority.Normal, "categoryId")]
    [InlineData("Valid title", "Valid description text", 1, (TicketPriority)99, "priority")]
    public void ValidateCreateTicket_WithInvalidInput_ThrowsValidationException(
        string title,
        string description,
        int categoryId,
        TicketPriority priority,
        string expectedField)
    {
        var request = new CreateTicketRequest
        {
            Title = title,
            Description = description,
            CategoryId = categoryId,
            Priority = priority
        };

        var act = () => RequestValidator.ValidateCreateTicket(request);

        act.Should().Throw<ValidationException>()
            .Which.Errors.Should().ContainKey(expectedField);
    }

    [Theory]
    [InlineData(TicketPriority.Low)]
    [InlineData(TicketPriority.Normal)]
    [InlineData(TicketPriority.High)]
    [InlineData(TicketPriority.Urgent)]
    public void ValidatePriority_WithDefinedValues_DoesNotThrow(TicketPriority priority)
    {
        var act = () => RequestValidator.ValidatePriority(priority);
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData((TicketPriority)0)]
    [InlineData((TicketPriority)5)]
    [InlineData((TicketPriority)255)]
    public void ValidatePriority_WithUndefinedValue_ThrowsValidationException(TicketPriority priority)
    {
        var act = () => RequestValidator.ValidatePriority(priority);
        act.Should().Throw<ValidationException>().Which.Errors.Should().ContainKey("priority");
    }

    [Theory]
    [InlineData(0, 10, "pageNumber")]
    [InlineData(-1, 10, "pageNumber")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, -5, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public void ValidatePagination_WithOutOfBoundsValues_ThrowsValidationException(
        int pageNumber,
        int pageSize,
        string expectedField)
    {
        var act = () => RequestValidator.ValidatePagination(pageNumber, pageSize);
        act.Should().Throw<ValidationException>().Which.Errors.Should().ContainKey(expectedField);
    }

    [Fact]
    public void ValidateTicketSearch_WithInvalidDateRangeAndSort_ThrowsValidationException()
    {
        var request = new TicketSearchRequest
        {
            PageNumber = 1,
            PageSize = 20,
            DateFrom = new DateTime(2026, 12, 20),
            DateTo = new DateTime(2026, 12, 10),
            SortBy = "DROP TABLE Tickets",
            SortDir = "sideways"
        };

        var act = () => RequestValidator.ValidateTicketSearch(request);
        var ex = act.Should().Throw<ValidationException>().Which;
        ex.Errors.Should().ContainKeys("dateRange", "sortBy", "sortDir");
    }
}
