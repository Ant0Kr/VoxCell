using Newtonsoft.Json.Linq;
using StreamJsonRpc;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using static VoxCell.WebApi.Services.OpenAiService;

namespace VoxCell.WebApi.Services;

public sealed class IterativeAiOrchestrator
{
	private readonly McpProcessClient _mcp;
	private readonly OpenAiService _openAi;
	private readonly ILogger<IterativeAiOrchestrator> _logger;

	public IterativeAiOrchestrator(McpProcessClient mcp, OpenAiService openAi, ILogger<IterativeAiOrchestrator> logger)
	{
		_mcp = mcp;
		_openAi = openAi;
		_logger = logger;
	}

	public sealed record OrchestratorStep(int Step, string Action, string? Tool, string? ArgumentsJson, JObject? ToolResult, string? Notes);
	public sealed record OrchestratorResult(bool Completed, List<OrchestratorStep> Steps, string? FinalMessage, string? Error);

	public async Task<OrchestratorResult> RunAsync(string userPrompt, int maxIterations, CancellationToken ct)
	{
		var steps = new List<OrchestratorStep>();
		
		try
		{
			await _mcp.EnsureInitializedAsync(ct);
			var toolsElement = await _mcp.ListToolsAsync();
			
			// Create conversation context once at the beginning
			var conversationContext = _openAi.CreateConversationContext(userPrompt, toolsElement);

			for (int i = 1; i <= maxIterations; i++)
			{
				// Get AI decision for next step using the persistent context
				var decision = await _openAi.AnalyzeAndDecideAsync(conversationContext, ct);

				_logger.LogInformation("Step {Step}: AI decided to {Action} - {Reasoning}",
					i, decision.ActionType, decision.Reasoning);

				switch (decision.ActionType.ToLowerInvariant())
				{
					case "tool_call":
						if (string.IsNullOrEmpty(decision.ToolName) || decision.ToolArguments == null)
						{
							steps.Add(new OrchestratorStep(i, "error", null, null, null,
								"AI requested tool call but didn't provide tool name or arguments"));
							return new OrchestratorResult(false, steps, null, "Invalid tool call request from AI");
						}

						// Execute tool
						JObject? toolResult = null;
						try
						{
							var resultElement = await _mcp.CallToolAsync(decision.ToolName, decision.ToolArguments, ct);
							toolResult = resultElement;

							// Add tool result to conversation context
							conversationContext.AddMessage(new OpenAiService.ChatMessageRecord("system",
								$"Tool execution result: {toolResult?.ToString()}"));

							steps.Add(new OrchestratorStep(i, "tool_call", decision.ToolName,
								decision.ToolArguments.ToString(), toolResult, decision.Reasoning));
						}
						catch (Exception ex)
						{
							steps.Add(new OrchestratorStep(i, "tool_error", decision.ToolName,
								decision.ToolArguments.ToString(), null, ex.Message));

							// Add error to conversation context so AI knows what happened
							conversationContext.AddMessage(new ChatMessageRecord("system",
								$"Tool execution failed: {ex.Message}"));
						}
						break;

					case "request_info":
						// AI needs more information from user
						steps.Add(new OrchestratorStep(i, "request_info", null, null, null,
							decision.Question ?? "AI requested more information"));

						// For now, we'll end here - in a real scenario, you'd wait for user response
						return new OrchestratorResult(false, steps,
							decision.Question ?? "I need more information to continue.", null);

					case "final_response":
						// AI has completed the task
						steps.Add(new OrchestratorStep(i, "final_response", null, null, null, decision.Reasoning));
						return new OrchestratorResult(true, steps,
							decision.FinalAnswer ?? "Task completed successfully.", null);

					default:
						steps.Add(new OrchestratorStep(i, "unknown_action", null, null, null,
							$"AI returned unknown action: {decision.ActionType}"));
						return new OrchestratorResult(false, steps, null,
							$"AI returned unknown action type: {decision.ActionType}");
				}
			}

			return new OrchestratorResult(false, steps, null, "Maximum iterations reached without completion");
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Iterative orchestration failed");
			return new OrchestratorResult(false, steps, null, ex.Message);
		}
	}
}
