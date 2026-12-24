using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Domain.Enums;
using Xunit;

namespace MiniHelpdesk.IntegrationTests;

[Collection("SqlServerIntegration")]
public class EnterpriseFeaturesIntegrationTests(HelpdeskWebAppFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private async Task<(HttpClient Client, LoginResponse Auth)> LoginAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    [Fact]
    public async Task Attachments_UploadValidateVirusScanDownloadAndDelete_WorksEndToEnd()
    {
        var (adminClient, _) = await LoginAsync("admin@minihelpdesk.local", "Admin@123!");

        // 1. Upload a valid text file
        var textBytes = Encoding.UTF8.GetBytes("Diagnostic log: VPN handshake timed out at 14:22 UTC.");
        using var validForm = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(textBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        validForm.Add(fileContent, "file", "vpn-diagnostic.txt");

        var uploadResp = await adminClient.PostAsync("/api/v1/tickets/1/attachments", validForm);
        uploadResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var uploaded = (await uploadResp.Content.ReadFromJsonAsync<TicketAttachmentDto>(JsonOptions))!;
        uploaded.OriginalFileName.Should().Be("vpn-diagnostic.txt");
        uploaded.VirusScanStatus.Should().StartWith("Clean");
        uploaded.FileSizeBytes.Should().Be(textBytes.Length);

        // 2. Reject EICAR virus signature via pluggable virus-scan hook
        var eicarBytes = Encoding.ASCII.GetBytes(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");
        using var eicarForm = new MultipartFormDataContent();
        var eicarContent = new ByteArrayContent(eicarBytes);
        eicarContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        eicarForm.Add(eicarContent, "file", "eicar.txt");

        var eicarResp = await adminClient.PostAsync("/api/v1/tickets/1/attachments", eicarForm);
        eicarResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await eicarResp.Content.ReadAsStringAsync()).Should().Contain("security scan");

        // 3. Reject disguised executable claiming to be image/png
        byte[] fakePng = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
        using var fakeForm = new MultipartFormDataContent();
        var fakeContent = new ByteArrayContent(fakePng);
        fakeContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        fakeForm.Add(fakeContent, "file", "malicious.png");

        var fakeResp = await adminClient.PostAsync("/api/v1/tickets/1/attachments", fakeForm);
        fakeResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 4. Download valid attachment and verify content
        var dlResp = await adminClient.GetAsync($"/api/v1/tickets/1/attachments/{uploaded.Id}/download");
        dlResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var downloadedBytes = await dlResp.Content.ReadAsByteArrayAsync();
        downloadedBytes.Should().Equal(textBytes);

        // 5. Delete attachment
        var delResp = await adminClient.DeleteAsync($"/api/v1/tickets/1/attachments/{uploaded.Id}");
        delResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var remaining = await adminClient.GetFromJsonAsync<List<TicketAttachmentDto>>("/api/v1/tickets/1/attachments", JsonOptions);
        remaining.Should().NotContain(a => a.Id == uploaded.Id);
    }

    [Fact]
    public async Task SlaDueDatesEscalationAndEmailNotifications_PersistToSqlServer()
    {
        var (adminClient, _) = await LoginAsync("admin@minihelpdesk.local", "Admin@123!");

        // Create an Urgent ticket assigned to Agent (ID 2) -> gets 4h SLA and sends TicketAssigned email
        var createResp = await adminClient.PostAsJsonAsync("/api/v1/tickets", new CreateTicketRequest
        {
            Title = "SLA Test: Production database connection spike",
            Description = "Testing SLA due date calculation, overdue escalation, and notification logs.",
            CategoryId = 1,
            Priority = TicketPriority.Urgent,
            AssignedUserId = 2
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = (await createResp.Content.ReadFromJsonAsync<TicketDto>(JsonOptions))!;
        ticket.SlaDueAt.Should().NotBeNull();
        (ticket.SlaDueAt!.Value - ticket.CreatedAt).TotalHours.Should().BeApproximately(4.0, 0.05);

        // Post a comment -> triggers CommentAdded email notification
        var commentResp = await adminClient.PostAsJsonAsync(
            $"/api/v1/tickets/{ticket.Id}/comments",
            new AddCommentRequest { Content = "Escalating to on-call engineering team." });
        commentResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // Trigger SLA escalation sweep (seeded open tickets > 24h old are overdue!)
        var slaResp = await adminClient.PostAsync("/api/v1/sla/run-escalations", null);
        slaResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var sweep1 = (await slaResp.Content.ReadFromJsonAsync<SlaEscalationRunResult>(JsonOptions))!;
        sweep1.EscalatedCount.Should().BeGreaterThan(0);

        // Second sweep immediately after should be idempotent (0 newly escalated)
        var slaResp2 = await adminClient.PostAsync("/api/v1/sla/run-escalations", null);
        var sweep2 = (await slaResp2.Content.ReadFromJsonAsync<SlaEscalationRunResult>(JsonOptions))!;
        sweep2.EscalatedCount.Should().Be(0);

        // Verify NotificationLogs recorded TicketAssigned, CommentAdded, and SlaOverdueEscalation
        await using var conn = new SqlConnection(factory.TestConnectionString);
        var logTypes = (await conn.QueryAsync<string>(
            "SELECT DISTINCT NotificationType FROM dbo.NotificationLogs WHERE Status = 'Sent'")).ToList();

        logTypes.Should().Contain(["TicketAssigned", "CommentAdded", "SlaOverdueEscalation"]);
    }

    [Fact]
    public async Task RefreshTokenRotationReuseDetectionAndServerSideAccessTokenRevocation_Enforced()
    {
        // 1. Login receives both AccessToken and RefreshToken
        var (client, login1) = await LoginAsync("agent@minihelpdesk.local", "Agent@123!");
        login1.RefreshToken.Should().NotBeNullOrWhiteSpace();

        // 2. Refresh rotates tokens
        var refreshResp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = login1.RefreshToken
        });
        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = (await refreshResp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions))!;
        rotated.RefreshToken.Should().NotBe(login1.RefreshToken);
        rotated.AccessToken.Should().NotBe(login1.AccessToken);

        // 3. Replaying old refresh token triggers reuse detection (401) AND revokes the rotated token's family!
        var replayResp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = login1.RefreshToken
        });
        replayResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var rotatedAfterReplay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = rotated.RefreshToken
        });
        rotatedAfterReplay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 4. Logout immediately invalidates the unexpired JWT AccessToken server-side via RevokedAccessTokens!
        var (client2, login2) = await LoginAsync("requester@minihelpdesk.local", "Requester@123!");
        (await client2.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        var logoutResp = await client2.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest
        {
            RefreshToken = login2.RefreshToken
        });
        logoutResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Re-sending the exact same Bearer JWT after logout must be rejected with 401!
        var staleClient = factory.CreateClient();
        staleClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login2.AccessToken);
        var afterLogoutResp = await staleClient.GetAsync("/api/v1/auth/me");
        afterLogoutResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
