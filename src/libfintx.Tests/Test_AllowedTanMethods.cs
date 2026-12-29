using System;
using libfintx.FinTS;
using Xunit;

namespace libfintx.Tests;

/// <summary>The check of the chosen TAN method against the methods the bank allows the user (3920).</summary>
[Collection("UPD")]
public class Test_AllowedTanMethods
{
    private static string Answer(string messages) =>
        $"HNHBK:1:3+000000000200+300+1+1+1:1'HIRMG:2:2+3060::Hinweise beachten.'HIRMS:3:2:4+{messages}'HNHBS:4:1+1'";

    private static FinTsClient Client(string? method)
    {
        var client = TestHelper.CreateTestClient();
        client.HIRMS = method;
        return client;
    }

    [Theory]
    [InlineData("3920::Zugelassene Zwei-Schritt-Verfahren.:910:940")]
    [InlineData("3920::Ein- ?+ Zwei-Schritt-Verfahren:910:940")]
    [InlineData("3920::Zugelassene Zwei-Schritt-Verfahren.+3920::Zugelassene Zwei-Schritt-Verfahren.:910:940")]
    public void ReadsTheAllowedMethods(string message)
    {
        var client = Client("940");

        client.Parse_Segments(Answer(message));

        Assert.Equal("910;940", client.HIRMSf);
        Assert.Equal("940", client.HIRMS);
    }

    [Fact]
    public void MethodOutsideTheAllowedOnes_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Client("940").Parse_Segments(Answer("3920::Zugelassene Zwei-Schritt-Verfahren.:910:913")));

        Assert.Contains("910;913", ex.Message);
    }

    [Fact]
    public void NoMethodNamed_ReturnsTheAnswerOfTheBank()
    {
        var client = Client("940");

        var messages = client.Parse_Segments(Answer("3920::Zugelassene Zwei-Schritt-Verfahren.+9010::Auftrag abgelehnt."));

        Assert.Contains(messages, m => m.Code == "9010" && m.Message == "Auftrag abgelehnt.");
        Assert.Equal("940", client.HIRMS);
    }

    [Fact]
    public void NoMethodNamedAndNoneChosen_ChoosesNone()
    {
        var client = Client(null);

        client.Parse_Segments(Answer("3920::Zugelassene Zwei-Schritt-Verfahren."));

        Assert.Null(client.HIRMS);
    }
}
