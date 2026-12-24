using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Services;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;
using Moq;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class EnterpriseFeaturesUnitTests
{
    [Theory]
    [InlineData(TicketPriority.Urgent, 4)]
    [InlineData(TicketPriority.High, 8)]
    [InlineData(TicketPriority.Normal, 24)]
    [InlineData(TicketPriority.Low, 72)]
    public void SlaPolicy_CalculatesExpectedTargetHours(TicketPriority priority, int expectedHours)
    {
        var created = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
        var due = SlaPolicy.CalculateDueAtUtc(created, priority);
        due.Should().Be(created.AddHours(expectedHours));
    }

    [Fact]
    public void SlaPolicy_DistinguishesBreachedAtRiskOnTrackAndCompleted()
    {
        var now = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

        SlaPolicy.GetSlaStatus(now.AddMinutes(-5), TicketStatus.Open, now).Should().Be("Breached");
        SlaPolicy.IsBreached(now.AddMinutes(-5), TicketStatus.Open, now).Should().BeTrue();

        SlaPolicy.GetSlaStatus(now.AddMinutes(45), TicketStatus.InProgress, now).Should().Be("AtRisk");
        SlaPolicy.GetSlaStatus(now.AddHours(6), TicketStatus.Open, now).Should().Be("OnTrack");

        // Resolved/Closed tickets are never actively breached
        SlaPolicy.GetSlaStatus(now.AddHours(-10), TicketStatus.Resolved, now).Should().Be("Completed");
        SlaPolicy.IsBreached(now.AddHours(-10), TicketStatus.Closed, now).Should().BeFalse();
    }

    [Fact]
    public void AttachmentValidationRules_AcceptsValidPngAndRejectsSpoofedExecutable()
    {
        byte[] validPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
        var validAct = () => AttachmentValidationRules.ValidateMetadataAndSignature("screenshot.png", "image/png", 1024, validPng);
        validAct.Should().NotThrow();

        // Spoofed Windows PE executable ("MZ") renamed to .png
        byte[] fakePng = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
        var spoofAct = () => AttachmentValidationRules.ValidateMetadataAndSignature("evil.png", "image/png", 1024, fakePng);
        spoofAct.Should().Throw<ValidationException>().WithMessage("*signature*");

        // Disallowed extension
        var exeAct = () => AttachmentValidationRules.ValidateMetadataAndSignature("installer.exe", "application/octet-stream", 1024, fakePng);
        exeAct.Should().Throw<ValidationException>().WithMessage("*extension*");

        // Oversized file (> 10 MB)
        var sizeAct = () => AttachmentValidationRules.ValidateMetadataAndSignature("big.png", "image/png", 11 * 1024 * 1024, validPng);
        sizeAct.Should().Throw<ValidationException>().WithMessage("*maximum allowed limit*");

        // Path traversal sanitization
        AttachmentValidationRules.SanitizeFileName(@"..\..\windows\system32\notes.txt").Should().Be("notes.txt");
    }

    [Fact]
    public async Task AttachmentService_WhenVirusScannerFlagsThreat_RejectsBeforePersisting()
    {
        var ticketRepo = new Mock<ITicketRepository>();
        var attachRepo = new Mock<IAttachmentRepository>();
        var storage = new Mock<IFileStorageService>();
        var scanner = new Mock<IVirusScanner>();

        ticketRepo.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketDto { Id = 10, TicketCode = "HD-2026-000010", CreatedByUserId = 1 });
        scanner.Setup(s => s.ScanAsync(It.IsAny<Stream>(), "notes.txt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VirusScanResult(false, "ClamAv", "EICAR-Test-Signature"));

        var sut = new AttachmentService(
            ticketRepo.Object,
            attachRepo.Object,
            storage.Object,
            scanner.Object,
            NullLogger<AttachmentService>.Instance);

        var bytes = Encoding.UTF8.GetBytes("test payload");
        using var stream = new MemoryStream(bytes);
        var input = new UploadAttachmentInput
        {
            FileName = "notes.txt",
            ContentType = "text/plain",
            FileSizeBytes = bytes.Length,
            Content = stream
        };

        var admin = new CurrentUserContext(1, "admin@minihelpdesk.local", "Admin", UserRoles.Admin);
        var act = () => sut.UploadAsync(10, input, admin);

        await act.Should().ThrowAsync<ValidationException>().WithMessage("*security scan*");
        storage.Verify(s => s.SaveAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        attachRepo.Verify(r => r.CreateAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AuthService_WhenRevokedRefreshTokenIsReused_RevokesEntireFamily()
    {
        var userRepo = new Mock<IUserRepository>();
        var hasher = new Mock<IPasswordHasher>();
        var jwtGen = new Mock<IJwtTokenGenerator>();
        var sessionRepo = new Mock<ITokenSessionRepository>();
        var revocationSvc = new Mock<ITokenRevocationService>();

        var familyId = Guid.NewGuid();
        sessionRepo.Setup(r => r.GetRefreshTokenByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RefreshToken
            {
                Id = 55,
                UserId = 1,
                FamilyId = familyId,
                RevokedAt = DateTime.UtcNow.AddMinutes(-2),
                ExpiresAt = DateTime.UtcNow.AddDays(5)
            });

        var sut = new AuthService(
            userRepo.Object,
            hasher.Object,
            jwtGen.Object,
            sessionRepo.Object,
            revocationSvc.Object,
            NullLogger<AuthService>.Instance);

        var act = () => sut.RefreshAsync("replayed-refresh-token");
        await act.Should().ThrowAsync<UnauthorizedException>().WithMessage("*suspicious token reuse*");

        sessionRepo.Verify(
            r => r.RevokeRefreshTokenFamilyAsync(familyId, It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task NotificationService_WhenEmailSenderThrows_LogsFailureWithoutThrowing()
    {
        var emailSender = new Mock<IEmailSender>();
        var logRepo = new Mock<INotificationLogRepository>();
        var userRepo = new Mock<IUserRepository>();

        emailSender.SetupGet(e => e.ProviderName).Returns("Smtp");
        emailSender.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP connection refused"));

        var sut = new NotificationService(
            emailSender.Object,
            logRepo.Object,
            userRepo.Object,
            NullLogger<NotificationService>.Instance);

        var ticket = new TicketDto
        {
            Id = 1,
            TicketCode = "HD-2026-000001",
            Title = "VPN down",
            CategoryName = "Technical Support",
            AssignedUserId = 2,
            AssignedUserName = "Jordan Lee",
            AssignedUserEmail = "agent@minihelpdesk.local"
        };

        var act = () => sut.NotifyTicketAssignedAsync(ticket, "Alex Morgan");
        await act.Should().NotThrowAsync();

        logRepo.Verify(
            r => r.LogAsync(It.Is<NotificationLog>(n => n.Status == "Failed" && n.NotificationType == "TicketAssigned"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void ValidateComment_WithInvalidParentCommentId_ThrowsValidationException()
    {
        var act = () => RequestValidator.ValidateComment(new AddCommentRequest
        {
            Content = "Valid reply text",
            ParentCommentId = 0
        });

        act.Should().Throw<ValidationException>()
            .Which.Errors.Should().ContainKey("parentCommentId");
    }

    [Theory]
    [InlineData("OldPass123!", "short1", "short1", "newPassword")]
    [InlineData("OldPass123!", "OnlyLettersHere", "OnlyLettersHere", "newPassword")]
    [InlineData("OldPass123!", "OldPass123!", "OldPass123!", "newPassword")]
    [InlineData("OldPass123!", "NewPass2026!", "Mismatch2026!", "confirmPassword")]
    public void ValidateChangePassword_WithInvalidInputs_ThrowsValidationException(
        string current,
        string next,
        string confirm,
        string expectedField)
    {
        var act = () => RequestValidator.ValidateChangePassword(new ChangePasswordRequest
        {
            CurrentPassword = current,
            NewPassword = next,
            ConfirmPassword = confirm
        });

        act.Should().Throw<ValidationException>()
            .Which.Errors.Should().ContainKey(expectedField);
    }
}
