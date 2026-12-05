using System.Text.Json;

using var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
{
    BaseAddress = new Uri("http://127.0.0.1:11434/"),
    Timeout = TimeSpan.FromSeconds(90)
};
var bridge = new Bridge(client);

if (args is ["--ask", _] or ["--ask", _, _])
{
    try
    {
        var answer = await bridge.AskAsync(args[1], args.Length == 3 ? args[2] : Bridge.DefaultModel);
        Console.WriteLine(answer.Text);
        Console.Error.WriteLine($"Local: {answer.Model} | input {answer.InputTokens} | output {answer.OutputTokens}");
        return 0;
    }
    catch (Exception ex) when (ex is ArgumentException or HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
    {
        Console.Error.WriteLine(Bridge.ErrorMessage(ex));
        return 1;
    }
}
if (args.Length != 0)
{
    Console.Error.WriteLine("Usage: OllamaDesktopBridge --ask \"your task\" [qwen2.5:3b|qwen3:8b]");
    return 2;
}

while (await Console.In.ReadLineAsync() is { } line)
{
    var response = await bridge.HandleAsync(line);
    if (response is not null)
    {
        await Console.Out.WriteLineAsync(JsonSerializer.Serialize(response));
        await Console.Out.FlushAsync();
    }
}
return 0;
