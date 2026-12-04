using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using libfintx.FinTS;
using libfintx.FinTS.BankParameterData;
using libfintx.FinTS.Data;
using libfintx.FinTS.UserParameterData;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace libfintx.Tests;

/// <summary>
/// A client given a customer system ID skips the synchronization, so the bank sends the bank
/// parameter data only when the stored ones are outdated. The client then takes the segment
/// versions from the stored ones. The user parameter data go to the store the caller chooses.
/// </summary>
[Collection("UPD")]
public class Test_StoredParameterData
{
    private static readonly ConnectionDetails Connection = new()
    {
        Blz = 1234567,
        UserId = "1234567"
    };

    private static string BankMessage()
    {
        string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Resources/BankMessage_1.txt");
        return File.ReadAllText(path);
    }

    private static FinTsClient CreateClient(IBpdStore bpdStore, IUpdStore updStore) =>
        new(Connection, bpdDataStore: bpdStore, loggerFactory: NullLoggerFactory.Instance, updDataStore: updStore);

    [Fact]
    public void StoredBankParameters_GiveTheSegmentVersions()
    {
        var bpdStore = new BdpInMemoryStore();
        var received = CreateClient(bpdStore, new UpdInMemoryStore());
        received.Parse_Segments(BankMessage());

        var stored = CreateClient(bpdStore, new UpdInMemoryStore());
        stored.HIRMS = received.HIRMS;
        stored.ApplyStoredBankParameters();

        Assert.Equal(received.HISALS, stored.HISALS);
        Assert.Equal(received.HIKAZS, stored.HIKAZS);
        Assert.Equal(received.HISPAS, stored.HISPAS);
        Assert.Equal(received.HITANS, stored.HITANS);
        Assert.NotEqual(0, stored.HITANS);
    }

    [Fact]
    public void StoredBankParameters_WithoutTanMethod_LeaveHktanOpen()
    {
        var bpdStore = new BdpInMemoryStore();
        CreateClient(bpdStore, new UpdInMemoryStore()).Parse_Segments(BankMessage());

        var stored = CreateClient(bpdStore, new UpdInMemoryStore());
        stored.ApplyStoredBankParameters();

        Assert.Equal(0, stored.HITANS);
        Assert.Equal(7, stored.HISALS);
    }

    [Fact]
    public void NoStoredBankParameters_ChangeNothing()
    {
        var client = CreateClient(new BdpInMemoryStore(), new UpdInMemoryStore());
        client.ApplyStoredBankParameters();

        Assert.Equal(0, client.HISALS);
        Assert.Equal(0, client.HITANS);
    }

    /// <summary>
    /// Without a customer system ID the client synchronizes first. The bank leaves the BPD out of that answer as well
    /// when the stored version is current, so the client has to take them from the store here too. Otherwise HISPAS
    /// stays unknown and a transfer falls back to pain.001.003.03, which the bank may not accept.
    /// </summary>
    [Fact]
    public async Task StoredBankParameters_AlsoAfterTheSynchronization()
    {
        var bpdStore = new BdpInMemoryStore();
        await bpdStore.SaveBPD(280, 12345678, "HIBPA:4:3:5+7+280:12345678+Test Bank+0+1+300+9999'"
            + "HISPAS:20:1:4+1+1+1+J:J:N:sepade?:xsd?:pain.001.001.03.xsd'");

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var requests = new List<string>();
        using var stop = new CancellationTokenSource();
        var server = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                TcpClient connection;
                try
                {
                    connection = await listener.AcceptTcpClientAsync(stop.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                using (connection)
                {
                    var request = await ReadRequestAsync(connection.GetStream());
                    lock (requests)
                        requests.Add(request);

                    // The synchronization answer carries no BPD, as the bank sends it when the stored version is current
                    var answer = request.Contains("HKSYN:")
                        ? "HNHBK:1:3+000000000100+300+DIALOG1+1'HIRMG:2:2+0010::Nachricht entgegengenommen.'HISYN:3:4:5+SYS1'HNHBS:4:1+1'"
                        : "HNHBK:1:3+000000000100+300+DIALOG2+1'HIRMG:2:2+0010::Nachricht entgegengenommen.'HNHBS:3:1+1'";
                    await WriteAnswerAsync(connection.GetStream(), answer);
                }
            }
        });

        try
        {
            var client = new FinTsClient(new ConnectionDetails
            {
                Url = $"http://127.0.0.1:{((IPEndPoint) listener.LocalEndpoint).Port}/",
                Blz = 12345678,
                UserId = "testuser",
                Pin = "testpin"
            }, bpdDataStore: bpdStore, loggerFactory: NullLoggerFactory.Instance, updDataStore: new UpdInMemoryStore());
            client.HIRMS = "902";

            var result = await client.InitializeConnection();

            Assert.True(result.IsSuccess);
            lock (requests)
                Assert.Contains(requests, r => r.Contains("HKSYN:"));
            Assert.Equal(1, client.HISPAS);
            Assert.Equal(1, client.HISPAS_Pain); // pain.001.001.03 from the stored HISPAS, not the fallback
        }
        finally
        {
            // The server leaves its loop before the listener stops, so that no accept meets a stopped listener
            stop.Cancel();
            await server;
            listener.Stop();
        }
    }

    private static async Task<string> ReadRequestAsync(NetworkStream stream)
    {
        var buffer = new List<byte>();
        var block = new byte[8192];
        int headerEnd = -1, length = -1;
        while (headerEnd < 0 || buffer.Count < headerEnd + length)
        {
            var read = await stream.ReadAsync(block, 0, block.Length);
            if (read == 0)
                break;

            buffer.AddRange(block.Take(read));
            var text = Encoding.ASCII.GetString(buffer.ToArray());
            var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd < 0 && end >= 0)
            {
                headerEnd = end + 4;
                var header = text.Substring(0, end).Split("\r\n")
                    .First(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                length = int.Parse(header.Split(':')[1].Trim());
            }
        }

        var body = Encoding.ASCII.GetString(buffer.ToArray(), headerEnd, length);
        return Encoding.Latin1.GetString(Convert.FromBase64String(body));
    }

    private static async Task WriteAnswerAsync(NetworkStream stream, string message)
    {
        var answer = Convert.ToBase64String(Encoding.Latin1.GetBytes(message));
        var response = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\n"
            + $"Content-Length: {answer.Length}\r\nConnection: close\r\n\r\n{answer}";
        var bytes = Encoding.ASCII.GetBytes(response);
        await stream.WriteAsync(bytes, 0, bytes.Length);
    }

    [Fact]
    public async Task UserParameters_GoToTheGivenStore()
    {
        var updStore = new UpdInMemoryStore();
        CreateClient(new BdpInMemoryStore(), updStore).Parse_Segments(BankMessage());

        var upd = await updStore.GetUPD(280, Connection.Blz, Connection.UserId);
        Assert.StartsWith("HIUPA", upd);
    }
}
