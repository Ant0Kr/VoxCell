using Newtonsoft.Json.Linq;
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

		public async Task<object> InvokeAsync(JObject args)
		{
			string range = args["range"]?.ToString() ?? "";
			if (!A1Validator.IsValidRange(range)) 
				return new { ok = false, error = "Invalid A1 range." };

			var rows = new List<IList<object>>();
			var valuesArray = args["values"] as JArray;
			if (valuesArray != null)
			{
				foreach (var row in valuesArray)
				{
					var arr = new List<object>();
					if (row is JArray rowArray)
					{
						foreach (var v in rowArray)
						{
							arr.Add(v.ToString());
						}
					}
					rows.Add(arr);
				}
			}

			string? sheetOverride = args["sheetId"]?.ToString();
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			await _sheets.UpdateRangeAsync(range, rows, sheetOverride);
			return new { ok = true };
		}
	}
}