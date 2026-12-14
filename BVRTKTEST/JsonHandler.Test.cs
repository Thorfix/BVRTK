using System.Text.Json;
using BVRTK.Components.Server.Backend;
using Xunit;

namespace BVRTKTEST;

public class JsonHandlerTest
{
    [Fact]
    public void DecodeSingleMessage()
    {
        var (list, isBatch) = JsonHandler.DecodeMessage("""{"jsonrpc":"2.0","method":"ListMethods","id":"1"}""");
        Assert.False(isBatch);
        var item = Assert.Single(list);
        Assert.Null(item.Error);
        Assert.Equal("2.0", item.Result?.JsonRpc);
        Assert.Equal("1", item.Result?.Id);
    }

    [Fact]
    public void DecodeBatchMessage()
    {
        var (list, isBatch) = JsonHandler.DecodeMessage("""
                                                         [
                                                           {"jsonrpc":"2.0","method":"ListMethods","id":"1"},
                                                           {"jsonrpc":"2.0","method":"ListMethods"}
                                                         ]
                                                         """);
        Assert.True(isBatch);
        Assert.Equal(2, list.Count);
        Assert.True(list[0].IdExists);
        Assert.False(list[1].IdExists); // Notification
    }

    [Fact]
    public void DecodeInvalidMessageReportsError()
    {
        var (list, isBatch) = JsonHandler.DecodeMessage("{ this is not json");
        Assert.False(isBatch);
        var item = Assert.Single(list);
        Assert.NotNull(item.Error);
        Assert.Null(item.Result);
    }

    [Fact]
    public void SerializationErrorMessageIsValidJson()
    {
        // Quotes, backslashes and line breaks in exception text must not break the JSON.
        var message = JsonHandler.BuildSerializationErrorMessage(new InvalidOperationException("bad \"value\" in C:\\path\nsecond line"));

        using var doc = JsonDocument.Parse(message);
        var root = doc.RootElement;
        Assert.Equal("2.0", root.GetProperty("jsonrpc").GetString());
        var error = root.GetProperty("error");
        Assert.Equal(4, error.GetProperty("code").GetInt32());
        Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()));
        var data = error.GetProperty("data");
        Assert.Equal("bad \"value\" in C:\\path\nsecond line", data.GetProperty("exceptionMessage").GetString());
        Assert.Equal(nameof(InvalidOperationException), data.GetProperty("exceptionType").GetString());
        Assert.Equal(JsonValueKind.Array, data.GetProperty("exceptionStackTrace").ValueKind);
    }
}
