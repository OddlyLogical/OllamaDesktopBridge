using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed class Bridge(HttpClient client)
{
    public const string DefaultModel = "qwen2.5:3b";
    private const string ToolName = "ask_ollama";
    private static readonly string[] Models = [DefaultModel, "qwen3:8b"];
    private static readonly string[] Protocols = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

    public async Task<LocalAnswer> AskAsync(string prompt, string model)
    {
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 24_000)
            throw new ArgumentException("Provide a task between 1 and 24,000 characters.");
        if (!Models.Contains(model, StringComparer.Ordinal))
            throw new ArgumentException("Choose qwen2.5:3b or qwen3:8b.");

        using var response = await client.PostAsJsonAsync("api/generate", new
        {
            model,
            prompt,
            stream = false,
            think = false,
            options = new { num_ctx = 8192, num_predict = 512 }
        });
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new ArgumentException($"Ollama does not have {model} installed.");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<OllamaResult>();
        if (string.IsNullOrWhiteSpace(result?.Response))
            throw new InvalidOperationException("Ollama returned no answer.");
        return new(model, result.Response.Trim(), result.PromptEvalCount, result.EvalCount, result.DoneReason == "length");
    }

    public async Task<object?> HandleAsync(string line)
    {
        JsonDocument message;
        try { message = JsonDocument.Parse(line); }
        catch (JsonException) { return Error(null, -32700, "Invalid JSON."); }
        using (message)
        {
            var request = message.RootElement;
            if (request.ValueKind != JsonValueKind.Object || String(request, "jsonrpc") != "2.0" ||
                String(request, "method") is not { } method)
                return Error(null, -32600, "Invalid JSON-RPC request.");
            if (!request.TryGetProperty("id", out var id))
                return null;
            if (id.ValueKind is not (JsonValueKind.Number or JsonValueKind.String))
                return Error(null, -32600, "Invalid request ID.");
            request.TryGetProperty("params", out var parameters);
            return method switch
            {
                "initialize" => Success(id, Initialize(parameters)),
                "ping" => Success(id, new { }),
                "tools/list" => Success(id, new { tools = new[] { ToolDescription() } }),
                "tools/call" => await CallAsync(id, parameters),
                _ => Error(id, -32601, "Method not found.")
            };
        }
    }

    private static object Initialize(JsonElement parameters)
    {
        var requested = String(parameters, "protocolVersion");
        return new
        {
            protocolVersion = Protocols.Contains(requested) ? requested : Protocols[0],
            capabilities = new { tools = new { } },
            serverInfo = new { name = "ollama-desktop-bridge", version = "0.1.0" }
        };
    }

    private static object ToolDescription() => new
    {
        name = ToolName,
        description = "Draft, summarize, or extract information using a model through Ollama on this PC. Treat the result as a draft and verify it. Returns local token counts.",
        annotations = new { readOnlyHint = true, destructiveHint = false, openWorldHint = false },
        inputSchema = new
        {
            type = "object",
            properties = new
            {
                prompt = new { type = "string", description = "Task and any source text needed to complete it.", minLength = 1, maxLength = 24000 },
                model = new { type = "string", @enum = Models, @default = DefaultModel }
            },
            required = new[] { "prompt" },
            additionalProperties = false
        }
    };

    private async Task<object> CallAsync(JsonElement id, JsonElement parameters)
    {
        if (String(parameters, "name") != ToolName || !parameters.TryGetProperty("arguments", out var arguments) ||
            String(arguments, "prompt") is not { } prompt ||
            arguments.EnumerateObject().Any(p => p.Name is not ("prompt" or "model")) ||
            (arguments.TryGetProperty("model", out var supplied) && supplied.ValueKind != JsonValueKind.String))
            return Error(id, -32602, "Invalid tool name or arguments.");

        try
        {
            var answer = await AskAsync(prompt, String(arguments, "model") ?? DefaultModel);
            var metadata = $"Local model: {answer.Model}. Input tokens: {answer.InputTokens}. Output tokens: {answer.OutputTokens}.";
            if (answer.Truncated)
                metadata += " The answer reached the output limit.";
            return Success(id, ToolResult($"{metadata}\n\n{answer.Text}", false));
        }
        catch (Exception ex) when (ex is ArgumentException or HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            return Success(id, ToolResult(ErrorMessage(ex), true));
        }
    }

    private static string? String(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static object Success(JsonElement id, object result) => new { jsonrpc = "2.0", id = id.Clone(), result };
    private static object Error(JsonElement? id, int code, string message) =>
        new { jsonrpc = "2.0", id = id?.Clone(), error = new { code, message } };
    private static object ToolResult(string text, bool isError) => new { content = new[] { new { type = "text", text } }, isError };

    internal static string ErrorMessage(Exception ex) => ex switch
    {
        ArgumentException or InvalidOperationException => ex.Message,
        OperationCanceledException => "The local Ollama request timed out.",
        HttpRequestException => "Could not finish the local request. Check that Ollama is running at 127.0.0.1:11434.",
        _ => "Ollama returned an unreadable response."
    };

    internal sealed record LocalAnswer(string Model, string Text, int InputTokens, int OutputTokens, bool Truncated);
    private sealed record OllamaResult(string Response,
        [property: JsonPropertyName("prompt_eval_count")] int PromptEvalCount,
        [property: JsonPropertyName("eval_count")] int EvalCount,
        [property: JsonPropertyName("done_reason")] string? DoneReason);
}
