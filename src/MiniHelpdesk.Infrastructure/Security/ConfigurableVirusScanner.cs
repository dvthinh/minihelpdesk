using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.Infrastructure.Security;

/// <summary>
/// Pluggable virus-scan hook supporting:
/// - "BasicSignature" (default): detects the standard EICAR antivirus test string for local dev/testing.
/// - "ClamAv": streams file bytes over ClamAV INSTREAM TCP protocol (Host:Port).
/// </summary>
public class ConfigurableVirusScanner(
    IConfiguration configuration,
    ILogger<ConfigurableVirusScanner> logger) : IVirusScanner
{
    private static readonly byte[] EicarSignature =
        Encoding.ASCII.GetBytes(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");

    public async Task<VirusScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var provider = configuration["VirusScanner:Provider"] ?? "BasicSignature";

        if (string.Equals(provider, "ClamAv", StringComparison.OrdinalIgnoreCase))
        {
            return await ScanWithClamAvAsync(content, fileName, cancellationToken);
        }

        return await ScanWithBasicSignatureAsync(content, cancellationToken);
    }

    private static async Task<VirusScanResult> ScanWithBasicSignatureAsync(Stream content, CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        var span = ms.GetBuffer().AsSpan(0, (int)ms.Length);

        if (span.IndexOf(EicarSignature) >= 0)
        {
            return new VirusScanResult(false, "BasicSignature", "EICAR-Test-Signature");
        }

        return new VirusScanResult(true, "BasicSignature");
    }

    private async Task<VirusScanResult> ScanWithClamAvAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        var host = configuration["VirusScanner:ClamAvHost"] ?? "127.0.0.1";
        var port = int.TryParse(configuration["VirusScanner:ClamAvPort"], out var p) ? p : 3310;
        var failClosed = !string.Equals(configuration["VirusScanner:FailOpen"], "true", StringComparison.OrdinalIgnoreCase);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cancellationToken);
            await using var stream = client.GetStream();

            var cmd = Encoding.ASCII.GetBytes("zINSTREAM\0");
            await stream.WriteAsync(cmd, cancellationToken);

            var chunk = new byte[8192];
            var sizePrefix = new byte[4];
            int bytesRead;
            while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
            {
                BinaryPrimitives.WriteUInt32BigEndian(sizePrefix, (uint)bytesRead);
                await stream.WriteAsync(sizePrefix, cancellationToken);
                await stream.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
            }

            // 0-length chunk terminates INSTREAM
            await stream.WriteAsync(new byte[4], cancellationToken);
            await stream.FlushAsync(cancellationToken);

            var respBuf = new byte[1024];
            var respLen = await stream.ReadAsync(respBuf, cancellationToken);
            var response = Encoding.ASCII.GetString(respBuf, 0, respLen).TrimEnd('\0', '\r', '\n');

            if (response.EndsWith("OK", StringComparison.OrdinalIgnoreCase))
            {
                return new VirusScanResult(true, "ClamAv");
            }

            if (response.EndsWith("FOUND", StringComparison.OrdinalIgnoreCase))
            {
                return new VirusScanResult(false, "ClamAv", response);
            }

            return new VirusScanResult(!failClosed, "ClamAv", $"Unexpected scanner response: {response}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ClamAV scan failed for {FileName} at {Host}:{Port}", fileName, host, port);
            return new VirusScanResult(!failClosed, "ClamAv", "Virus scanner unreachable");
        }
    }
}
