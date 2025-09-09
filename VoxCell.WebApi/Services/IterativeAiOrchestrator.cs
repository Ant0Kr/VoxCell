using StreamJsonRpc;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace VoxCell.WebApi.Services;

public sealed class IterativeAiOrchestrator
{
	private readonly McpProcessClient _mcp;
	private readonly ILogger<IterativeAiOrchestrator> _logger;

	public IterativeAiOrchestrator(McpProcessClient mcp, ILogger<IterativeAiOrchestrator> logger)
	{
		_mcp = mcp;
		_logger = logger;
	}

	public sealed record OrchestratorStep(int Step, string Action, string? Tool, string? ArgumentsJson, JsonElement? ToolResult, string? Notes);
	public sealed record OrchestratorResult(bool Completed, List<OrchestratorStep> Steps, string? FinalMessage, string? Error);

	public async Task<OrchestratorResult> RunAsync(string userPrompt, int maxIterations, CancellationToken ct)
	{
		var steps = new List<OrchestratorStep>();
		try
		{
			await _mcp.EnsureInitializedAsync(ct);
			var toolsElement = await _mcp.ListToolsAsync(ct); // { tools: [...] }
			string conversationState = string.Empty; // accumulate context (very naive)

			for (int i = 1; i <= maxIterations; i++)
			{
				var decision = Plan(toolsElement, userPrompt, conversationState);
				if (decision.Tool is null)
				{
					steps.Add(new OrchestratorStep(i, "finish", null, null, null, decision.Notes));
					return new OrchestratorResult(true, steps, decision.Notes, null);
				}

				JsonElement? toolResult = null;
				try
				{
					var resultElement = await _mcp.CallToolAsync(decision.Tool, decision.Arguments!.Value, ct);
					toolResult = resultElement;
				}
				catch (Exception ex)
				{
					steps.Add(new OrchestratorStep(i, "tool_error", decision.Tool, decision.ArgumentsJson, null, ex.Message));
					return new OrchestratorResult(false, steps, null, ex.Message);
				}

				steps.Add(new OrchestratorStep(i, "tool_call", decision.Tool, decision.ArgumentsJson, toolResult, decision.Notes));
				conversationState += $"\nTool {decision.Tool} => {toolResult?.GetRawText()}";
			}

			return new OrchestratorResult(false, steps, null, "Max iterations reached");
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Iterative orchestration failed");
			return new OrchestratorResult(false, steps, null, ex.Message);
		}
	}

	private (string? Tool, JsonElement? Arguments, string? ArgumentsJson, string Notes) Plan(JsonElement toolsObj, string userPrompt, string state)
	{
		var json = JsonDocument.Parse("{\"cell\":\"Sheet1!D19\",\"value\":\"demo value\"}").RootElement;
		return ("sheets.set_cell", json, json.GetRawText(), "Setting a single cell (heuristic)");
		// Simple heuristic just to exercise tools.
		/*var promptLower = userPrompt.ToLowerInvariant();
		if (promptLower.Contains("set cell") || promptLower.Contains("single cell"))
		{
			var json = JsonDocument.Parse("{\"cell\":\"Sheet1!D19\",\"value\":\"demo value\"}").RootElement;
			return ("sheets.set_cell", json, json.GetRawText(), "Setting a single cell (heuristic)");
		}
		if (promptLower.Contains("append"))
		{
			var json = JsonDocument.Parse("{\"range\":\"Sheet1!A:E\",\"values\":[\"demo cell\"]}").RootElement;
			return ("sheets.append_row", json, json.GetRawText(), "Appending a demo row (heuristic)");
		}
		if (promptLower.Contains("update") || promptLower.Contains("range"))
		{
			var json = JsonDocument.Parse("{\"range\":\"Sheet1!B2:C3\",\"values\":[[\"v1\",\"v2\"],[\"v3\",\"v4\"]]}").RootElement;
			return ("sheets.update_range", json, json.GetRawText(), "Updating range with demo matrix (heuristic)");
		}
		return (null, null, null, "No tool needed. Finishing.");*/
	}
}
