using System.Collections.Generic;
using libfintx.FinTS;
using libfintx.FinTS.Data;
using Xunit;

namespace libfintx.Tests;

/// <summary>
/// The MT940 statement request names the account in the form of the HKKAZ version the bank
/// offers, and carries the period and the touchdown point in every version.
/// </summary>
[Collection("UPD")]
public class Test_HKKAZ
{
    private static readonly AccountInformation Account = new()
    {
        AccountIban = "DE02120300000015910698", AccountBic = "BYLADEM1001", AccountNumber = "15910698",
        AccountBankCode = "12030000", AccountType = "Girokonto", AccountPermissions = new List<AccountPermission>(),
    };

    private static string Segment(int version, string fromDate, string toDate, string startpoint)
    {
        var previous = UPD.AccountList;
        UPD.AccountList = new List<AccountInformation> { Account };
        try
        {
            var client = TestHelper.CreateTestClient(new ConnectionDetails { Account = "15910698", Blz = 12030000 });
            client.HIKAZS = version;
            return HKKAZ.Segment(client, fromDate, toDate, startpoint);
        }
        finally
        {
            UPD.AccountList = previous;
        }
    }

    [Theory]
    [InlineData(null, null, null, "+N'")]
    [InlineData("20261101", "20261130", null, "+N+20261101+20261130'")]
    [InlineData(null, null, "ABC123", "+N++++ABC123'")]
    [InlineData("20261101", "20261130", "ABC123", "+N+20261101+20261130++ABC123'")]
    public void Version6_NamesTheAccountWithoutIban(string fromDate, string toDate, string startpoint, string rest)
    {
        Assert.Equal("HKKAZ:3:6+15910698::280:12030000" + rest, Segment(6, fromDate, toDate, startpoint));
    }

    [Theory]
    [InlineData(null, null, null, "+N'")]
    [InlineData("20261101", "20261130", null, "+N+20261101+20261130'")]
    [InlineData(null, null, "ABC123", "+N++++ABC123'")]
    [InlineData("20261101", "20261130", "ABC123", "+N+20261101+20261130++ABC123'")]
    public void Version7_NamesTheAccountWithIbanAndBic(string fromDate, string toDate, string startpoint, string rest)
    {
        Assert.Equal("HKKAZ:3:7+DE02120300000015910698:BYLADEM1001:15910698::280:12030000" + rest,
            Segment(7, fromDate, toDate, startpoint));
    }
}
