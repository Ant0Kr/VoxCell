using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using VoxCell.WebApi.Services;

namespace VoxCell.WebApi.Controllers
{
	[ApiController]
	[Route("[controller]")]
	public class ChatController : ControllerBase
	{
		private readonly IterativeAiOrchestrator _orchestrator;
		private readonly ILogger<ChatController> _logger;

		public ChatController(IterativeAiOrchestrator orchestrator, ILogger<ChatController> logger)
		{
			_orchestrator = orchestrator;
			_logger = logger;
		}

		public sealed record AiRequest(string Prompt, int MaxIterations = 5);
		public sealed record AiStep(int Step, string Action, string? Tool, string? ArgumentsJson, JsonElement? ToolResult, string? Notes);
		public sealed record AiResponse(string Prompt, bool Completed, List<AiStep> Steps, string? FinalMessage, string? Error);

		[HttpPost("request")]
		public async Task<ActionResult<AiResponse>> PostAsync([FromBody] AiRequest req, CancellationToken ct)
		{
			if (string.IsNullOrWhiteSpace(req.Prompt)) return BadRequest("Prompt required");
			try
			{
				var result = await _orchestrator.RunAsync(req.Prompt, req.MaxIterations, ct);
				return Ok(new AiResponse(
					Prompt: req.Prompt,
					Completed: result.Completed,
					Steps: result.Steps.Select(s => new AiStep(s.Step, s.Action, s.Tool, s.ArgumentsJson, s.ToolResult, s.Notes)).ToList(),
					FinalMessage: result.FinalMessage,
					Error: result.Error
				));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "AI request failed");
				return StatusCode(500, new AiResponse(req.Prompt, false, new List<AiStep>(), null, ex.Message));
			}
		}
	}
}
