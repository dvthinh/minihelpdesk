using FluentAssertions;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Rules;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class TicketStatusTransitionTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, UserRoles.Agent, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, UserRoles.Agent, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Closed, UserRoles.Admin, true)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved, UserRoles.Agent, true)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Open, UserRoles.Agent, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, UserRoles.Agent, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress, UserRoles.Agent, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, UserRoles.Admin, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, UserRoles.Agent, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress, UserRoles.Admin, false)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Open, UserRoles.Admin, false)]
    [InlineData(TicketStatus.Open, TicketStatus.Open, UserRoles.Admin, false)]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, UserRoles.Requester, false)]
    public void CanTransition_EnforcesWorkflowAndRoleRules(
        TicketStatus current,
        TicketStatus next,
        string role,
        bool expected)
    {
        var result = TicketStatusTransitions.CanTransition(current, next, role);
        result.Should().Be(expected);
    }
}
