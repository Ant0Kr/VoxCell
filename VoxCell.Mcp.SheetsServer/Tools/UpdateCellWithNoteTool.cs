using Newtonsoft.Json.Linq;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class UpdateCellWithNoteTool : ITool
	{
		private readonly GoogleSheetsClient _sheets;
		private readonly HashSet<string> _allow;

		public UpdateCellWithNoteTool(GoogleSheetsClient sheets, IEnumerable<string> allowList)
		{
			_sheets = sheets;
			_allow = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Update a specific cell with value and optional note/comment.",
			inputSchema = new
			{
				type = "object",
				required = new[] { "cell", "value" },
				properties = new
				{
					cell = new { type = "string", description = "Single cell A1 reference, e.g. 'Leads!B2' or 'B2'." },
					value = new { type = "string", description = "Value to put into the cell." },
					note = new { type = "string", description = "Optional note/comment to add to the cell." },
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
			string? note = args["note"]?.ToString();
			string? sheetOverride = args["sheetId"]?.ToString();
			
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			try
			{
				await _sheets.UpdateCellWithNoteAsync(cell, value, note, sheetOverride);
				return new { 
					ok = true,
					message = !string.IsNullOrWhiteSpace(note) 
						? $"Updated cell {cell} with value '{value}' and note '{note}'"
						: $"Updated cell {cell} with value '{value}'"
				};
			}
			catch (Exception ex)
			{
				return new { ok = false, error = ex.Message };
			}
		}
	}
}