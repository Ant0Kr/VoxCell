using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VoxCell.Mcp.SheetsServer.Google;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public sealed class ToolRegistry
	{
		private readonly Dictionary<string, ITool> _map;

		public ToolRegistry(GoogleSheetsClient? sheetsClient, string[] allowList)
		{
			_map = new();

			// Примерные инструменты (работают только если есть sheetsClient)
			if (sheetsClient is not null)
			{
				_map["sheets.append_row"] = new AppendRowTool(sheetsClient, allowList);
				_map["sheets.update_range"] = new UpdateRangeTool(sheetsClient, allowList);
				_map["sheets.set_cell"] = new SetCellTool(sheetsClient, allowList);
			}
		}

		public IEnumerable<object> Describe() => _map.Select(kv => kv.Value.Describe(kv.Key));

		public Task<object> InvokeAsync(string name, JsonElement args)
		{
			if (!_map.TryGetValue(name, out var tool)) throw new KeyNotFoundException(name);
			return tool.InvokeAsync(args);
		}
	}

	public interface ITool
	{
		// Вернуть описание для tools/list (имя, описание, JSON-схема аргументов)
		object Describe(string name);

		// Выполнить инструмент с аргументами
		Task<object> InvokeAsync(JsonElement args);
	}
}
