using System.Text;
using FluentAssertions;
using MiniHelpdesk.Application.Common;
using Xunit;

namespace MiniHelpdesk.UnitTests;

public class CsvExporterTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Normal text", "Normal text")]
    [InlineData("Hello, world", "\"Hello, world\"")]
    [InlineData("Say \"hello\"", "\"Say \"\"hello\"\"\"")]
    [InlineData("Line1\nLine2", "\"Line1\nLine2\"")]
    public void EscapeCell_AppliesRfc4180Quoting(string? input, string expected)
    {
        CsvExporter.EscapeCell(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("=SUM(A1:A5)", "\"'=SUM(A1:A5)\"")]
    [InlineData("+cmd|' /C calc'!A0", "\"'+cmd|' /C calc'!A0\"")]
    [InlineData("-2+3+cmd|' /C calc'!A0", "\"'-2+3+cmd|' /C calc'!A0\"")]
    [InlineData("@SUM(1+1)*cmd|' /C calc'!A0", "\"'@SUM(1+1)*cmd|' /C calc'!A0\"")]
    [InlineData("   =HYPERLINK(\"http://evil.example\")", "\"'   =HYPERLINK(\"\"http://evil.example\"\")\"")]
    [InlineData("\t=1+1", "\"'\t=1+1\"")]
    public void EscapeCell_NeutralizesCsvFormulaInjectionPayloads(string input, string expected)
    {
        CsvExporter.EscapeCell(input).Should().Be(expected);
    }

    [Fact]
    public void BuildCsv_OutputsUtf8BomHeadersAndEscapedRows()
    {
        var bytes = CsvExporter.BuildCsv(
            ["Code", "Title"],
            [(Code: "HD-2026-000001", Title: "=1+1, \"urgent\"")],
            row => [row.Code, row.Title]);

        // UTF-8 BOM check
        bytes[0].Should().Be(0xEF);
        bytes[1].Should().Be(0xBB);
        bytes[2].Should().Be(0xBF);

        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        text.Should().Contain("Code,Title");
        text.Should().Contain("HD-2026-000001,\"'=1+1, \"\"urgent\"\"\"");
    }
}
