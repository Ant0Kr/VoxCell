using System.Text.Json;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class UpdateRangeTool : ITool
	{
		private readonly GoogleSheetsClient _sheets;
		private readonly HashSet<string> _allow;

		public UpdateRangeTool(GoogleSheetsClient sheets, IEnumerable<string> allowList)
		{
			_sheets = sheets;
			_allow = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Update a rectangular A1 range with a 2D values matrix.",
			inputSchema = new
			{
				type = "object",
				required = new[] { "range", "values" },
				properties = new
				{
					range = new { type = "string", description = "A1 range, e.g. 'Leads!B2:D5'." },
					values = new
					{
						type = "array",
						description = "2D array of rows.",
						items = new { type = "array", items = new { type = "string" } }
					},
					sheetId = new { type = "string", description = "Optional: override spreadsheet ID (must be allow-listed)." }
				}
			}
		};

		public async Task<object> InvokeAsync(JsonElement args)
		{
			string range = args.TryGetProperty("range", out var r) ? r.GetString() ?? "" : "";
			if (!A1Validator.IsValidRange(range)) return new { ok = false, error = "Invalid A1 range." };

			var rows = new List<IList<object>>();
			foreach (var row in args.GetProperty("values").EnumerateArray())
			{
				var arr = new List<object>();
				foreach (var v in row.EnumerateArray())
					arr.Add(v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString());
				rows.Add(arr);
			}

			string? sheetOverride = args.TryGetProperty("sheetId", out var so) ? so.GetString() : null;
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			await _sheets.UpdateRangeAsync(range, rows, sheetOverride);
			return new { ok = true };
		}
	}
}
