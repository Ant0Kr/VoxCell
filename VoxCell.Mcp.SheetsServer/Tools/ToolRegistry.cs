using Newtonsoft.Json.Linq;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class ToolRegistry
	{
		private readonly Dictionary<string, ITool> _map;

		public ToolRegistry(GoogleSheetsClient? sheetsClient, string[] allowList)
		{
			_map = new();

			if (sheetsClient is not null)
			{
				_map["sheets.append_row"] = new AppendRowTool(sheetsClient, allowList);
				_map["sheets.update_range"] = new UpdateRangeTool(sheetsClient, allowList);
				_map["sheets.set_cell"] = new SetCellTool(sheetsClient, allowList);
				_map["sheets.get_sheets_list"] = new GetSheetsListTool(sheetsClient, allowList);
				_map["sheets.get_sheet_data"] = new GetSheetDataTool(sheetsClient, allowList);
				_map["sheets.update_cell_with_note"] = new UpdateCellWithNoteTool(sheetsClient, allowList);
			}
		}

		public IEnumerable<object> Describe() => _map.Select(kv => kv.Value.Describe(kv.Key));

		public Task<object> InvokeAsync(string name, JObject args)
		{
			if (!_map.TryGetValue(name, out var tool)) throw new KeyNotFoundException(name);
			return tool.InvokeAsync(args);
		}
	}

	public interface ITool
	{
		object Describe(string name);

		Task<object> InvokeAsync(JObject args);
	}
}
