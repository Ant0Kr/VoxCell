using StreamJsonRpc;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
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

		var formatter = new JsonMessageFormatter(Encoding.UTF8);
		var handler = new HeaderDelimitedMessageHandler(
			Console.OpenStandardOutput(),
			Console.OpenStandardInput(),
			formatter);

		var rpc = new JsonRpc(handler, new McpHandler(tools));

		rpc.StartListening();

		await Task.Delay(Timeout.Infinite);
	}
}