using Newtonsoft.Json.Linq;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class SetCellTool : ITool
	{
		private readonly GoogleSheetsClient _sheetsClient;
		private readonly HashSet<string> _allowList;

		public SetCellTool(GoogleSheetsClient sheetsClient, IEnumerable<string> allowList)
		{
			_sheetsClient = sheetsClient;
			_allowList = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Set the value of a single cell (A1 address).",
			inputSchema = new
			{
				type = "object",
				required = new[] { "cell", "value" },
				properties = new
				{
					cell = new { type = "string", description = "Single cell A1 reference, e.g. 'Leads!B2' or 'B2'." },
					value = new { type = "string", description = "Value to put into the cell." },
					sheetId = new { type = "string", description = "Optional: override spreadsheet ID (must be allow-listed)." }
				}
			}
		};

		public async Task<object> InvokeAsync(JObject args)
		{
			string cell = args["cell"]?.ToString() ?? "";
			if (string.IsNullOrWhiteSpace(cell) || !A1Validator.IsValidRange(cell))
				return new { ok = false, error = "Invalid cell A1 reference." };

			string value = args["value"]?.ToString() ?? "";
			string? sheetOverride = args["sheetId"]?.ToString();
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allowList.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			// Represent single cell update as a 1x1 range update
			await _sheetsClient.UpdateRangeAsync(cell, new List<IList<object>> { new List<object> { value } }, sheetOverride);
			return new { ok = true };
		}
	}
}
