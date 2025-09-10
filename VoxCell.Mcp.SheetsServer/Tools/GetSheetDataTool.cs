using Newtonsoft.Json.Linq;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class GetSheetDataTool : ITool
	{
		private readonly GoogleSheetsClient _sheets;
		private readonly HashSet<string> _allow;

		public GetSheetDataTool(GoogleSheetsClient sheets, IEnumerable<string> allowList)
		{
			_sheets = sheets;
			_allow = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Get all data from a specific sheet for analysis.",
			inputSchema = new
			{
				type = "object",
				required = new[] { "sheetName" },
				properties = new
				{
					sheetName = new { type = "string", description = "Name of the sheet/tab to read." },
					sheetId = new { type = "string", description = "Optional: override spreadsheet ID (must be allow-listed)." }
				}
			}
		};

		public async Task<object> InvokeAsync(JObject args)
		{
			string sheetName = args["sheetName"]?.ToString() ?? "";
			if (string.IsNullOrWhiteSpace(sheetName))
				return new { ok = false, error = "sheetName is required." };

			string? sheetOverride = args["sheetId"]?.ToString();
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			try
			{
				var sheetData = await _sheets.GetSheetDataAsync(sheetName, sheetOverride);
				return new { 
					ok = true,
					sheetName = sheetData.SheetName,
					sheetId = sheetData.SheetId,
					rowCount = sheetData.RowCount,
					columnCount = sheetData.ColumnCount,
					data = sheetData.Data,
					range = sheetData.Range,
					lastUpdated = sheetData.LastUpdated
				};
			}
			catch (Exception ex)
			{
				return new { ok = false, error = ex.Message };
			}
		}
	}
}