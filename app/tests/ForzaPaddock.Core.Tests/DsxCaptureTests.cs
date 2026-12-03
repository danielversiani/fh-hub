using System.Text;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Tests;

public class DsxCaptureTests
{
    [Theory]
    [InlineData("6969", 6969)]
    [InlineData(" 7001\r\n", 7001)]
    [InlineData("", DsxCapture.DefaultPort)]
    [InlineData("abc", DsxCapture.DefaultPort)]
    [InlineData("0", DsxCapture.DefaultPort)]
    [InlineData("70000", DsxCapture.DefaultPort)]
    [InlineData(null, DsxCapture.DefaultPort)]
    public void ThePortComesFromDsxsFile(string? text, int port) => Assert.Equal(port, DsxCapture.ParsePort(text));

    [Fact]
    public void ATextMessageIsKeptAsEscapedText()
    {
        var data = Encoding.UTF8.GetBytes("{\"instructions\":[{\"type\":1,\"parameters\":[0,2,\"a\\\\b\"]}]}\n");
        var line = DsxCapture.Line(638000000000000000, "re", data, data.Length);
        Assert.Equal("{\"t\":638000000000000000,\"from\":\"re\",\"text\":\"{\\\"instructions\\\":[{\\\"type\\\":1,\\\"parameters\\\":[0,2,\\\"a\\\\\\\\b\\\"]}]}\\n\"}", line);
    }

    [Fact]
    public void BytesThatAreNotTextGoInBase64()
    {
        var data = new byte[] { 0x02, 0xFF, 0x00, 0x41 };
        var line = DsxCapture.Line(1, "dsx", data, data.Length);
        Assert.Equal("{\"t\":1,\"from\":\"dsx\",\"b64\":\"Av8AQQ==\"}", line);
        Assert.Null(DsxCapture.AsText(new byte[] { 0xC3, 0x28 }, 2));
    }

    [Fact]
    public void TheHeaderNamesThePortsAndTheTelemetryFile()
    {
        Assert.Equal("{\"format\":\"fp-dsx-relay-1\",\"start\":5,\"dsxPort\":6969,\"relayPort\":6970,\"telemetry\":\"20261203-201500.fpdiag\"}",
            DsxCapture.Header(5, 6969, DsxCapture.RelayPort, "20261203-201500.fpdiag"));
        Assert.EndsWith("\"telemetry\":null}", DsxCapture.Header(5, 6969, 6970, null));
    }

    [Fact]
    public void TwoAnswersThatDifferOnlyInTimeHaveTheSameKey()
    {
        byte[] Answer(string time, int battery) => Encoding.UTF8.GetBytes("{\"Status\":\"DSX Received UDP Instructions\",\"TimeReceived\":\"" + time + "\",\"BatteryLevel\":" + battery + "}");
        var a = Answer("12/3/2026 5:11:56 PM", 100);
        var b = Answer("12/3/2026 5:12:01 PM", 100);
        var c = Answer("12/3/2026 5:12:01 PM", 90);
        Assert.Equal(DsxCapture.ReplyKey(a, a.Length), DsxCapture.ReplyKey(b, b.Length));
        Assert.NotEqual(DsxCapture.ReplyKey(b, b.Length), DsxCapture.ReplyKey(c, c.Length));
    }
}
