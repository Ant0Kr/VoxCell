using StreamJsonRpc;
using System.Text;
using VoxCell.Mcp.SheetsServer;
using VoxCell.Mcp.SheetsServer.Google;
using VoxCell.Mcp.SheetsServer.Tools;

internal class Program
{
	private static async Task Main(string[] args)
	{
		var saJsonPath = Environment.GetEnvironmentVariable("GOOGLE_SA_JSON_PATH"); // путь к .json ключу
		var sheetId = Environment.GetEnvironmentVariable("GOOGLE_SHEET_ID");     // ID таблицы по умолчанию
		var allowList = (Environment.GetEnvironmentVariable("SHEETS_ALLOWLIST") ?? "")
						.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

		GoogleSheetsClient? sheetsClient = null;
		if (!string.IsNullOrWhiteSpace(saJsonPath) && !string.IsNullOrWhiteSpace(sheetId))
		{
			sheetsClient = new GoogleSheetsClient(sheetId!, saJsonPath!);
		}

		var tools = new ToolRegistry(sheetsClient, allowList);

		var formatter = new JsonMessageFormatter(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		var handler = new NewLineDelimitedMessageHandler(
			Console.OpenStandardOutput(),
			Console.OpenStandardInput(),
			formatter);

		var ts = new System.Diagnostics.TraceSource(nameof(JsonRpc)) { Switch = { Level = System.Diagnostics.SourceLevels.Verbose } };
		ts.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Console.Error));
		var rpc = new JsonRpc(handler, new McpHandler(tools)) { TraceSource = ts };

		rpc.StartListening();

		await Task.Delay(Timeout.Infinite);
	}
}