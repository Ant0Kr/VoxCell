using Newtonsoft.Json.Linq;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class GetSheetsListTool : ITool
	{
		private readonly GoogleSheetsClient _sheets;
		private readonly HashSet<string> _allow;

		public GetSheetsListTool(GoogleSheetsClient sheets, IEnumerable<string> allowList)
		{
			_sheets = sheets;
			_allow = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Get list of all sheets (tabs) in a spreadsheet.",
			inputSchema = new
			{
				type = "object",
				properties = new
				{
					sheetId = new { type = "string", description = "Optional: override spreadsheet ID (must be allow-listed)." }
				}
			}
		};

		public async Task<object> InvokeAsync(JObject args)
		{
			string? sheetOverride = args["sheetId"]?.ToString();
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			try
			{
				var sheets = await _sheets.GetSheetsListAsync(sheetOverride);
				return new { 
					ok = true, 
					sheets = sheets.Select(s => new {
						sheetId = s.SheetId,
						title = s.Title,
						rowCount = s.RowCount,
						columnCount = s.ColumnCount
					}).ToList()
				};
			}
			catch (Exception ex)
			{
				return new { ok = false, error = ex.Message };
			}
		}
	}
}