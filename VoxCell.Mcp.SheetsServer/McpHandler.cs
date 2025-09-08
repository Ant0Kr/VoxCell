using StreamJsonRpc;
using System.Text.Json;
using VoxCell.Mcp.SheetsServer.Tools;

namespace VoxCell.Mcp.SheetsServer
{
	public sealed class McpHandler
	{
		private readonly ToolRegistry _tools;

		public McpHandler(ToolRegistry tools) => _tools = tools;

		[JsonRpcMethod("initialize")]
		public object Initialize()
		{
			return new
			{
				protocolVersion = "2024-11-05",
				serverInfo = new { name = "voxcell-mcp-sheets", version = "0.1.0" },
				capabilities = new
				{
					tools = new { listChanged = false }
				}
			};
		}

		[JsonRpcMethod("tools/list")]
		public object ToolsList()
		{
			return new { tools = _tools.Describe() };
		}

		[JsonRpcMethod("tools/call")]
		public async Task<object> ToolsCallAsync(string name, JsonElement arguments)
		{
			try
			{
				return await _tools.InvokeAsync(name, arguments);
			}
			catch (KeyNotFoundException)
			{
				return new { ok = false, error = $"Tool '{name}' not found." };
			}
			catch (Exception ex)
			{
				return new { ok = false, error = ex.Message };
			}
		}
	}
}
