using FluentAssertions;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Rules;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class AuthorizationPolicyTests
{
    [Fact]
    public void Admin_HasFullTicketAndManagementAccess()
    {
        TicketAuthorizationRules.CanViewTicket(1, UserRoles.Admin, createdByUserId: 99, assignedUserId: 50).Should().BeTrue();
        TicketAuthorizationRules.CanEditTicket(1, UserRoles.Admin, 99, 50, TicketStatus.Closed).Should().BeTrue();
        TicketAuthorizationRules.CanChangeStatus(1, UserRoles.Admin, 99, 50).Should().BeTrue();
        TicketAuthorizationRules.CanChangePriority(1, UserRoles.Admin, 99, 50).Should().BeTrue();
        TicketAuthorizationRules.CanAssignTicket(UserRoles.Admin).Should().BeTrue();
        TicketAuthorizationRules.CanManageCategories(UserRoles.Admin).Should().BeTrue();
        TicketAuthorizationRules.CanManageUsers(UserRoles.Admin).Should().BeTrue();
        TicketAuthorizationRules.CanViewReports(UserRoles.Admin).Should().BeTrue();
    }

    [Fact]
    public void Agent_CanAccessAssignedUnassignedAndSelfCreatedTicketsOnly()
    {
        const int agentId = 2;
        const int otherAgentId = 3;
        const int requesterId = 4;

        TicketAuthorizationRules.CanViewTicket(agentId, UserRoles.Agent, requesterId, agentId).Should().BeTrue();
        TicketAuthorizationRules.CanViewTicket(agentId, UserRoles.Agent, requesterId, null).Should().BeTrue();
        TicketAuthorizationRules.CanViewTicket(agentId, UserRoles.Agent, agentId, otherAgentId).Should().BeTrue();
        TicketAuthorizationRules.CanViewTicket(agentId, UserRoles.Agent, requesterId, otherAgentId).Should().BeFalse();

        TicketAuthorizationRules.CanEditTicket(agentId, UserRoles.Agent, requesterId, agentId, TicketStatus.InProgress).Should().BeTrue();
        TicketAuthorizationRules.CanEditTicket(agentId, UserRoles.Agent, requesterId, agentId, TicketStatus.Closed).Should().BeFalse();

        TicketAuthorizationRules.CanAssignTicket(UserRoles.Agent).Should().BeFalse();
        TicketAuthorizationRules.CanManageUsers(UserRoles.Agent).Should().BeFalse();
        TicketAuthorizationRules.CanManageCategories(UserRoles.Agent).Should().BeFalse();
        TicketAuthorizationRules.CanViewReports(UserRoles.Agent).Should().BeFalse();
    }

    [Fact]
    public void Requester_CanOnlyViewOwnTicketsEditWhileOpenAndCannotPerformAgentOrAdminActions()
    {
        const int requesterId = 10;
        const int otherRequesterId = 11;

        TicketAuthorizationRules.CanViewTicket(requesterId, UserRoles.Requester, requesterId, 2).Should().BeTrue();
        TicketAuthorizationRules.CanViewTicket(requesterId, UserRoles.Requester, otherRequesterId, 2).Should().BeFalse();

        TicketAuthorizationRules.CanEditTicket(requesterId, UserRoles.Requester, requesterId, 2, TicketStatus.Open).Should().BeTrue();
        TicketAuthorizationRules.CanEditTicket(requesterId, UserRoles.Requester, requesterId, 2, TicketStatus.InProgress).Should().BeFalse();

        TicketAuthorizationRules.CanChangeStatus(requesterId, UserRoles.Requester, requesterId, 2).Should().BeFalse();
        TicketAuthorizationRules.CanChangePriority(requesterId, UserRoles.Requester, requesterId, 2).Should().BeFalse();
        TicketAuthorizationRules.CanAssignTicket(UserRoles.Requester).Should().BeFalse();
        TicketAuthorizationRules.CanManageUsers(UserRoles.Requester).Should().BeFalse();
        TicketAuthorizationRules.CanManageCategories(UserRoles.Requester).Should().BeFalse();
        TicketAuthorizationRules.CanViewReports(UserRoles.Requester).Should().BeFalse();
    }
}
