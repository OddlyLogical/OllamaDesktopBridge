# Ollama Desktop Bridge

A standalone .NET 10 bridge for sending a text task to an existing Ollama instance. Useful for drafts, summaries, and extraction. It calls Ollama at `127.0.0.1:11434` and returns the answer with Ollama's local token counts. It accepts the installed `qwen2.5:3b` and `qwen3:8b` tags. No model download is triggered by the bridge.

## Run directly

With the .NET 10 SDK and Ollama running, use PowerShell from the source folder:

```powershell
dotnet run --project src/OllamaDesktopBridge -- --ask "Summarize: The gate opened and Tom got out safely."
```

From an extracted plugin package, using the .NET 10 runtime:

```powershell
dotnet ./server/OllamaDesktopBridge.dll --ask "Summarize this in one line."
```

Append `qwen3:8b` to use the larger installed model. Forward only the text needed for the task. Results are drafts and local token counts do not measure hosted savings.

## Use as a ChatGPT Desktop tool

The package contains a Windows-ready MCP server and a plugin manifest. When your workspace offers ZIP upload for desktop plugins, import the ZIP through its plugin controls, open a local ChatGPT Desktop thread, and invoke **Ollama Desktop Bridge**. Test with “Use Ask Ollama to summarize this in one sentence.” ChatGPT can use the result in its reply. ChatGPT still coordinates the conversation.

ZIP upload and local execution depend on the host and workspace. OpenAI limits public directory submissions for desktop-only plugins with local MCP servers to approved partners. This package has been tested as an MCP server and has not been installed or verified in ChatGPT Desktop. It does not configure automatic routing across chats.

- [ChatGPT plugin installation and upload](https://help.openai.com/en/articles/20001256-plugins-in-chatgpt)
- [Desktop-only plugin packaging](https://developers.openai.com/plugins/deploy/desktop-only)

## Build the plugin package

Run [pack.ps1](pack.ps1) in PowerShell. It writes the ZIP to `artifacts/OllamaDesktopBridge.zip`.

## Architecture and troubleshooting

The bridge runs as a .NET console process. With no arguments, it reads one MCP JSON-RPC message per line from standard input and writes replies to standard output. The `ask_ollama` tool and the `--ask` command use the same Ollama client. It sends the prompt to the local `/api/generate` endpoint with a 90-second timeout. The plugin manifest launches the packaged DLL in stdio mode.

- If the bridge cannot reach Ollama, check that Ollama is running and that the host launching the bridge can access `127.0.0.1:11434`.
- Run `ollama list` to check that the selected model tag is already installed. The default is `qwen2.5:3b`.
- If direct invocation works but the plugin fails, check that the desktop host can launch `dotnet` and reach Ollama on loopback.
