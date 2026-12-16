using System;
using System.Collections.Generic;
using libfintx.Sepa;
using libfintx.Sepa.Helper;
using Xunit;

namespace libfintx.Tests;

/// <summary>
/// Die EndToEndId muss so an die Bank gehen, wie der Aufrufer sie gesetzt hat – sie kommt als
/// EREF zurück und ist der Schlüssel zum Abgleich. Länge und Zeichenvorrat prüft das Schema nicht,
/// deshalb prüft sie SepaHelper.ValidateEndToEndId und lehnt ungültige Werte ab, statt sie
/// umzuschreiben.
/// </summary>
public class Test_EndToEndIdValidation
{
    [Theory]
    [InlineData("KA-2026-001")]
    [InlineData("RE/2026/1")]
    [InlineData("RE-2026 12")]
    [InlineData("a.b,c:d(e)f'g+h?i-j")]
    [InlineData("12345678901234567890123456789012345")] // genau 35 Zeichen
    public void Accepts_valid_references(string reference)
    {
        Assert.Equal(reference, SepaHelper.ValidateEndToEndId(reference));
    }

    [Theory]
    [InlineData("Rechnung-Ä-2026-12")]
    [InlineData("RE_2026_000123")]
    [InlineData("123456789012345678901234567890123456")] // 36 Zeichen
    [InlineData("/RE-2026-12")]
    [InlineData("RE-2026-12/")]
    [InlineData("RE//2026")]
    [InlineData("RE&2026")]
    [InlineData("RE-2026-1\n")]
    [InlineData("RE-2026-1\r\n")]
    public void Rejects_invalid_references(string reference)
    {
        Assert.Throws<ArgumentException>(() => SepaHelper.ValidateEndToEndId(reference));
    }

    [Fact]
    public void Null_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => SepaHelper.ValidateEndToEndId(null));
    }

    [Fact]
    public void Collective_builders_write_the_reference_unchanged()
    {
        var data = new List<Pain00100203CtData> { Data("KA-RE/2026-001-abc123") };
        const string expected = "<EndToEndId>KA-RE/2026-001-abc123</EndToEndId>";

        Assert.Contains(expected, pain00100103.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
        Assert.Contains(expected, pain00100203.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
        Assert.Contains(expected, pain00100303.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
    }

    [Fact]
    public void Collective_builders_reject_invalid_references()
    {
        var data = new List<Pain00100203CtData> { Data("RE_2026_000123") };

        Assert.Throws<ArgumentException>(() =>
            pain00100103.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
        Assert.Throws<ArgumentException>(() =>
            pain00100203.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
        Assert.Throws<ArgumentException>(() =>
            pain00100303.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When()));
    }

    [Fact]
    public void Empty_reference_keeps_NOTPROVIDED()
    {
        var data = new List<Pain00100203CtData> { Data(null) };

        var xml = pain00100203.Create("Auftraggeber", "DE001", "BIC", data, "1", 1.00m, When());

        Assert.Contains("<EndToEndId>NOTPROVIDED</EndToEndId>", xml);
    }

    private static Pain00100203CtData Data(string endToEndId) => new()
    {
        Receiver = "Empfänger",
        ReceiverIban = "DE89370400440532013000",
        ReceiverBic = "COBADEFFXXX",
        Amount = 1.00m,
        Usage = "Rechnung 1",
        EndToEndId = endToEndId
    };

    private static DateTime When() => new(2026, 12, 15);
}
