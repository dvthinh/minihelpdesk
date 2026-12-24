using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.DTOs.Dashboard;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Domain.Enums;
using Xunit;

namespace MiniHelpdesk.IntegrationTests;

public class HelpdeskApiIntegrationTests(HelpdeskWebAppFactory factory) : IClassFixture<HelpdeskWebAppFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private HttpClient CreateAnonymousClient() => factory.CreateClient();

    private async Task<(HttpClient Client, LoginResponse Auth)> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await loginResp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions))!;
        auth.AccessToken.Should().NotBeNullOrWhiteSpace();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsJwtTokenAndUserWithoutPasswordHash()
    {
        var client = CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = "admin@minihelpdesk.local",
            Password = "Admin@123!"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rawBody = await response.Content.ReadAsStringAsync();
        rawBody.Should().NotContain("passwordHash", because: "password hashes must never be exposed");

        var payload = JsonSerializer.Deserialize<LoginResponse>(rawBody, JsonOptions)!;
        payload.AccessToken.Should().NotBeNullOrWhiteSpace();
        payload.User.Email.Should().Be("admin@minihelpdesk.local");
        payload.User.Role.Should().Be(UserRoles.Admin);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_Returns401Unauthorized()
    {
        var client = CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = "admin@minihelpdesk.local",
            Password = "WrongPassword123!"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoints_WithoutToken_Return401Unauthorized()
    {
        var client = CreateAnonymousClient();

        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/v1/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/v1/tickets")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FullTicketLifecycle_CreateGetSearchStatusCommentAndHistory_WorksAgainstSqlServer()
    {
        var (requesterClient, _) = await CreateAuthenticatedClientAsync("requester@minihelpdesk.local", "Requester@123!");
        var (agentClient, _) = await CreateAuthenticatedClientAsync("agent@minihelpdesk.local", "Agent@123!");
        var (adminClient, _) = await CreateAuthenticatedClientAsync("admin@minihelpdesk.local", "Admin@123!");

        // 1. Fetch active categories
        var categories = await requesterClient.GetFromJsonAsync<List<CategoryDto>>("/api/v1/categories?onlyActive=true", JsonOptions);
        categories.Should().NotBeNullOrEmpty();
        var techCategoryId = categories!.First().Id;

        // 2. Requester creates a ticket
        var createResp = await requesterClient.PostAsJsonAsync("/api/v1/tickets", new CreateTicketRequest
        {
            Title = "Integration Test Ticket: VPN split-tunnel issue",
            Description = "Automated integration test verifying concurrency-safe TicketCode generation and SQL persistence.",
            CategoryId = techCategoryId,
            Priority = TicketPriority.High
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = (await createResp.Content.ReadFromJsonAsync<TicketDto>(JsonOptions))!;
        created.Id.Should().BeGreaterThan(0);
        created.TicketCode.Should().MatchRegex(@"^HD-\d{4}-\d{6}$");
        created.Status.Should().Be(TicketStatus.Open);
        created.Priority.Should().Be(TicketPriority.High);

        // 3. Get by ID
        var fetched = await requesterClient.GetFromJsonAsync<TicketDto>($"/api/v1/tickets/{created.Id}", JsonOptions);
        fetched.Should().NotBeNull();
        fetched!.TicketCode.Should().Be(created.TicketCode);

        // 4. Search & Filter with server-side pagination
        var searchResult = await adminClient.GetFromJsonAsync<PagedResult<TicketDto>>(
            $"/api/v1/tickets?keyword={Uri.EscapeDataString(created.TicketCode)}&priority=High&pageNumber=1&pageSize=5",
            JsonOptions);
        searchResult.Should().NotBeNull();
        searchResult!.TotalCount.Should().Be(1);
        searchResult.Items.Should().ContainSingle(t => t.Id == created.Id);

        // 5. Agent updates ticket status (Open -> InProgress)
        var statusResp = await agentClient.PatchAsJsonAsync(
            $"/api/v1/tickets/{created.Id}/status",
            new ChangeTicketStatusRequest { Status = TicketStatus.InProgress });
        statusResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedStatus = (await statusResp.Content.ReadFromJsonAsync<TicketDto>(JsonOptions))!;
        updatedStatus.Status.Should().Be(TicketStatus.InProgress);

        // 6. Requester adds a comment
        var commentResp = await requesterClient.PostAsJsonAsync(
            $"/api/v1/tickets/{created.Id}/comments",
            new AddCommentRequest { Content = "Attaching additional diagnostic details from client workstation." });
        commentResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var comments = await requesterClient.GetFromJsonAsync<List<TicketCommentDto>>(
            $"/api/v1/tickets/{created.Id}/comments",
            JsonOptions);
        comments.Should().ContainSingle(c => c.Content.Contains("diagnostic details"));

        // 7. Verify transactional TicketHistory recorded Created and StatusChanged
        var history = await adminClient.GetFromJsonAsync<List<TicketHistoryDto>>(
            $"/api/v1/tickets/{created.Id}/history",
            JsonOptions);
        history.Should().NotBeNull();
        history!.Select(h => h.Action).Should().Contain(["Created", "StatusChanged"]);
    }

    [Fact]
    public async Task AuthorizationRestrictions_EnforcedServerSideAcrossRoles()
    {
        var (requesterClient, _) = await CreateAuthenticatedClientAsync("requester@minihelpdesk.local", "Requester@123!");
        var (requester2Client, _) = await CreateAuthenticatedClientAsync("requester2@minihelpdesk.local", "Requester@123!");
        var (agentClient, _) = await CreateAuthenticatedClientAsync("agent@minihelpdesk.local", "Agent@123!");
        var (adminClient, _) = await CreateAuthenticatedClientAsync("admin@minihelpdesk.local", "Admin@123!");

        // Requester cannot manage users, categories, or view reports
        (await requesterClient.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await requesterClient.PostAsJsonAsync("/api/v1/categories", new CreateCategoryRequest { Name = "Unauthorized" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await requesterClient.GetAsync("/api/v1/reports/tickets-by-status")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Agent cannot manage users or assign tickets
        (await agentClient.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await agentClient.PatchAsJsonAsync("/api/v1/tickets/1/assign", new AssignTicketRequest { AssignedUserId = 2 }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Requester 1 creates a ticket; Requester 2 must NOT be able to view it
        var createdResp = await requesterClient.PostAsJsonAsync("/api/v1/tickets", new CreateTicketRequest
        {
            Title = "Private requester ticket",
            Description = "Contains confidential HR account details.",
            CategoryId = 1,
            Priority = TicketPriority.Normal
        });
        createdResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = (await createdResp.Content.ReadFromJsonAsync<TicketDto>(JsonOptions))!;

        (await requester2Client.GetAsync($"/api/v1/tickets/{ticket.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Requester cannot change ticket status
        (await requesterClient.PatchAsJsonAsync($"/api/v1/tickets/{ticket.Id}/status", new ChangeTicketStatusRequest { Status = TicketStatus.Closed }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin CAN access dashboard & export CSV
        var summary = await adminClient.GetFromJsonAsync<DashboardSummaryDto>("/api/v1/dashboard/summary", JsonOptions);
        summary.Should().NotBeNull();
        summary!.TotalTickets.Should().BeGreaterThanOrEqualTo(30);

        var csvResp = await adminClient.GetAsync("/api/v1/reports/export-csv");
        csvResp.StatusCode.Should().Be(HttpStatusCode.OK);
        csvResp.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var csvText = await csvResp.Content.ReadAsStringAsync();
        csvText.Should().Contain("TicketCode,Title,Category,Priority,Status");
    }
}
