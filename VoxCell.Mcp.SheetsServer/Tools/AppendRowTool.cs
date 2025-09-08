using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class AppendRowTool : ITool
	{
		private readonly GoogleSheetsClient _sheets;
		private readonly HashSet<string> _allow;

		public AppendRowTool(GoogleSheetsClient sheets, IEnumerable<string> allowList)
		{
			_sheets = sheets;
			_allow = new HashSet<string>(allowList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
		}

		public object Describe(string name) => new
		{
			name,
			description = "Append a single row into a sheet range (A1 notation).",
			inputSchema = new
			{
				type = "object",
				required = new[] { "range", "values" },
				properties = new
				{
					range = new { type = "string", description = "A1 range, e.g. 'Leads!A:E'." },
					values = new { type = "array", items = new { type = "string" }, description = "Row cells left→right." },
					sheetId = new { type = "string", description = "Optional: override spreadsheet ID (must be allow-listed)." }
				}
			}
		};

		public async Task<object> InvokeAsync(JsonElement args)
		{
			string range = args.TryGetProperty("range", out var r) ? r.GetString() ?? "" : "";
			if (!A1Validator.IsValidRange(range)) return new { ok = false, error = "Invalid A1 range." };

			var values = new List<object>();
			foreach (var v in args.GetProperty("values").EnumerateArray())
				values.Add(v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString());

			string? sheetOverride = args.TryGetProperty("sheetId", out var so) ? so.GetString() : null;
			if (!string.IsNullOrWhiteSpace(sheetOverride) && !_allow.Contains(sheetOverride!))
				return new { ok = false, error = "sheetId is not in allow-list." };

			await _sheets.AppendRowAsync(range, values, sheetOverride);
			return new { ok = true };
		}
	}
}
