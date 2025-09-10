using Newtonsoft.Json.Linq;
using StreamJsonRpc;
using System.Text.Json;
using VoxCell.Mcp.SheetsServer.Tools;

namespace VoxCell.Mcp.SheetsServer
{
	public sealed class McpHandler
	{
		private readonly ToolRegistry _tools;

		public McpHandler(ToolRegistry tools) => _tools = tools;

		public sealed class InitializeParams
		{
			public string? ProtocolVersion { get; set; }
			public JObject? Capabilities { get; set; }
			public ClientInfoDto? ClientInfo { get; set; }
		}

		public sealed class ClientInfoDto
		{
			public string? Name { get; set; }
			public string? Version { get; set; }
		}

		[JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
		public object Initialize(InitializeParams _)
	   => new
	   {
		   protocolVersion = "2024-11-05",
		   serverInfo = new { name = "voxcell-mcp", version = "0.1.0" },
		   capabilities = new { tools = new { listChanged = false } }
	   };

		[JsonRpcMethod("tools/list")]
		public object ToolsList()
		{
			return new { tools = _tools.Describe() };
		}

		[JsonRpcMethod("tools/call")]
		public async Task<object> ToolsCallAsync(string name, JObject arguments)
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
