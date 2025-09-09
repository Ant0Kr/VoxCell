using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using StreamJsonRpc;

namespace VoxCell.WebApi.Services;

public sealed class McpProcessClient : IHostedService, IAsyncDisposable
{
	private readonly ILogger<McpProcessClient> _logger;
	private readonly IConfiguration _cfg;
	private Process? _proc;
	private JsonRpc? _rpc;
	private readonly SemaphoreSlim _initGate = new(1, 1);
	private bool _initialized;

	public McpProcessClient(ILogger<McpProcessClient> logger, IConfiguration cfg)
	{
		_logger = logger;
		_cfg = cfg;
	}

	public Task StartAsync(CancellationToken cancellationToken)
	{
		EnsureProcessStarted();
		return Task.CompletedTask;
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		try
		{
			if (_proc is { HasExited: false })
			{
				_proc.Kill(entireProcessTree: true);
				await _proc.WaitForExitAsync(cancellationToken);
			}
		}
		catch { }
	}

	private void EnsureProcessStarted()
	{
		if (_rpc != null) return;

		var exe = _cfg["MCP_EXE"];
		if (string.IsNullOrWhiteSpace(exe))
		{
			exe = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "VoxCell.Mcp.SheetsServer", "bin", "Debug", "net9.0", "VoxCell.Mcp.SheetsServer.exe");
			exe = Path.GetFullPath(exe);
		}
		if (!File.Exists(exe)) throw new FileNotFoundException("MCP executable not found", exe);

		var psi = new ProcessStartInfo
		{
			FileName = exe,
			UseShellExecute = false,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};

		_proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start MCP process");
		_proc.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) _logger.LogDebug("[MCP STDERR] {Line}", e.Data); };
		_proc.BeginErrorReadLine();

		var formatter = new JsonMessageFormatter(new UTF8Encoding(false));
		var handler = new NewLineDelimitedMessageHandler(
			_proc.StandardInput.BaseStream,
			_proc.StandardOutput.BaseStream,
			formatter);

		_rpc = new JsonRpc(handler);
		_rpc.Disconnected += (s, e) => _logger.LogWarning("MCP disconnected: {Reason}", e.Reason);

		var ts = new TraceSource(nameof(JsonRpc)) { Switch = { Level = SourceLevels.Verbose } };
		ts.Listeners.Add(new TextWriterTraceListener(Console.Error));
		_rpc.TraceSource = ts;

		_rpc.StartListening();
	}

	public async Task EnsureInitializedAsync(CancellationToken ct)
	{
		if (_initialized) return;
		await _initGate.WaitAsync(ct);
		try
		{
			if (_initialized) return;
			EnsureProcessStarted();
			var initParams = new
			{
				protocolVersion = "2024-11-05",
				capabilities = new { },
				clientInfo = new { name = "webapi", version = "1.0" }
			};
			await _rpc!.InvokeWithParameterObjectAsync<object>("initialize", initParams, ct);
			_initialized = true;
			_logger.LogInformation("MCP initialized");
		}
		finally
		{
			_initGate.Release();
		}
	}

	// Get as dynamic object first, then convert to JsonElement to avoid deserialization issues
	public async Task<JsonElement> ListToolsAsync()
	{
		var obj = await _rpc!.InvokeAsync<object>("tools/list");
		var json = JsonConvert.SerializeObject(obj);
		using var doc = JsonDocument.Parse(json);
		return doc.RootElement.Clone(); // Clone so document can be disposed
	}

	public async Task<JsonElement> CallToolAsync(string toolName, JsonElement args, CancellationToken ct)
	{
		var obj = await _rpc!.InvokeWithParameterObjectAsync<object>("tools/call", new object[] { toolName, args }, ct);
		var json = JsonConvert.SerializeObject(obj);
		using var doc = JsonDocument.Parse(json);
		return doc.RootElement.Clone(); // Clone so document can be disposed
	}

	public async ValueTask DisposeAsync()
	{
		if (_rpc is IAsyncDisposable ad) await ad.DisposeAsync();
		_rpc = null;
		if (_proc != null)
		{
			try
			{
				if (!_proc.HasExited) _proc.Kill(entireProcessTree: true);
			}
			catch (InvalidOperationException) { }
			_proc.Dispose();
		}
		_initGate.Dispose();
	}
}
