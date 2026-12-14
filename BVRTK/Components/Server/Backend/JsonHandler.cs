using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using BVRTK.Components.Server.Request;
using BVRTK.Components.Server.Response;
using JsonRpcRequestSerializerContext = BVRTK.Components.Server.Request.JsonRpcRequestSerializerContext;
using JsonRpcResponseSerializerContext = BVRTK.Components.Server.Response.JsonRpcResponseSerializerContext;

namespace BVRTK.Components.Server.Backend;

public static class JsonHandler
{
    private static bool IsBatch(string jsonString)
    {
        return jsonString.Trim().StartsWith('[');
    }

    /// <summary>
    /// Will decode an incoming JSON string into JSON RPC 2.0 message objects.
    /// Supports both single messages and batches, that is lists of messages.
    /// </summary>
    /// <param name="jsonString"></param>
    /// <returns></returns>
    public static Tuple<List<JsonRpcResult>, bool> DecodeMessage(string jsonString)
    {
        var result = new List<JsonRpcResult>();
        var isBatch = IsBatch(jsonString);
        if (isBatch)
        {
            // Batch
            try
            {
                var list = JsonSerializer.Deserialize<List<JsonRpcRequest>>(jsonString, JsonRpcRequestSerializerContext.Default.ListJsonRpcRequest) ?? [];
                foreach (var item in list)
                {
                    result.Add(new JsonRpcResult(null, item));
                }
            }
            catch (Exception ex)
            {
                result.Add(new JsonRpcResult($"[{ex.Source}] {ex.Message}", null));
            }
        }
        else
        {
            // Single
            try
            {
                var instance = JsonSerializer.Deserialize<JsonRpcRequest>(jsonString, JsonRpcRequestSerializerContext.Default.JsonRpcRequest);
                if (instance != null)
                {
                    // Successfully parsed incoming message
                    result.Add(new JsonRpcResult(null, instance));
                }
                else
                {
                    // Not sure if this can even happen, if it fails it probably throws and is caught below.
                    result.Add(new JsonRpcResult("Unable to deserialize message.", null));
                }
            }
            catch (Exception ex)
            {
                result.Add(new JsonRpcResult($"[{ex.Source}] {ex.Message}", null));
            }
        }

        return new Tuple<List<JsonRpcResult>, bool>(result, isBatch);
    }

    /// <summary>
    /// Will take a list of response instances and encode them into a JSON string.
    /// This supports single messages and a batch of messages, handles errors too.
    /// </summary>
    /// <param name="responseList"></param>
    /// <param name="isBatch"></param>
    /// <returns></returns>
    public static string EncodeMessage(List<JsonRpcResponse> responseList, bool isBatch)
    {
        string message;
        try
        {
            message = isBatch 
                ? JsonSerializer.Serialize(responseList, JsonRpcResponseSerializerContext.Default.ListJsonRpcResponse) 
                : JsonSerializer.Serialize(responseList.First(), JsonRpcResponseSerializerContext.Default.JsonRpcResponse);
        }
        catch (Exception ex)
        {
            message = BuildSerializationErrorMessage(ex);
        }

        return message;
    }

    /// <summary>
    /// Builds the JSON error message returned when a response could not be serialized.
    /// </summary>
    public static string BuildSerializationErrorMessage(Exception ex)
    {
        const EJsonRpcErrorCode errorCode = EJsonRpcErrorCode.FailedSerialization;
        var errorMessage = ErrorBuilder.GetErrorMessage(errorCode);

        // The below matches JsonRpcResponse with JsonRpcError, what ErrorBuilder.BuildWithException() would output.
        // It is written with a JSON writer so that exception text is escaped and the output is always valid JSON.
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("jsonrpc", "2.0");
            writer.WriteStartObject("error");
            writer.WriteNumber("code", (int)errorCode);
            writer.WriteString("message", errorMessage);
            writer.WriteStartObject("data");
            writer.WriteString("requestMethod", Enum.GetName(EJsonRpcMethod.Unknown));
            writer.WriteString("exceptionMessage", ex.Message);
            writer.WriteString("exceptionType", ex.GetType().Name);
            writer.WriteString("exceptionSource", ex.Source);
            writer.WriteStartArray("exceptionStackTrace");
            foreach (var row in ErrorBuilder.GetLocalStackTrace(ex.StackTrace)) writer.WriteStringValue(row);
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteNull("id");
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static JsonRpcResultParams<T> DecodeParams<T>(JsonElement? jsonElement, JsonTypeInfo<T> jsonTypeInfo) where T : class, new()
    {
        try
        {
            var decodedParams = jsonElement is JsonElement element
                ? element.Deserialize(jsonTypeInfo)
                : null;
            return new JsonRpcResultParams<T>(decodedParams, null);
        }
        catch (Exception ex)
        {
            return new JsonRpcResultParams<T>(null, ex);
        }
    }

    public static JsonRpcResultParams<T> DecodeParamsOrDefault<T>(JsonElement? jsonElement, JsonTypeInfo<T> jsonTypeInfo) where T : class, new()
    {
        try
        {
            var decodedParams = jsonElement is JsonElement element
                ? element.Deserialize(jsonTypeInfo)
                : new T();
            return new JsonRpcResultParams<T>(decodedParams, null);
        }
        catch (Exception ex)
        {
            return new JsonRpcResultParams<T>(new T(), ex);
        }
    }
}

public readonly struct JsonRpcResult(string? error, JsonRpcRequest? result)
{
    [MemberNotNullWhen(true, nameof(Result))]
    public bool IdExists => Result?.Id != null;
    [MemberNotNullWhen(true, nameof(Result))]
    public bool ParamsExists => Result?.Params != null;
    public string? Error { get; } = error;
    public JsonRpcRequest? Result { get; } = result;
}

public readonly struct JsonRpcResultParams<T>(T? result, Exception? exception) where T : class, new()
{
    [MemberNotNullWhen(true, nameof(Result))]
    [MemberNotNullWhen(false, nameof(Exception))]
    public bool Success => Result != null && Exception == null;
    public T? Result { get; }  = result;
    public Exception? Exception { get; } = exception;
}