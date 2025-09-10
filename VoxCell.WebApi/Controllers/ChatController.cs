using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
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
		public sealed record AiStep(int Step, string Action, string? Tool, string? ArgumentsJson, JObject? ToolResult, string? Notes);
		public sealed record AiResponse(string Prompt, bool Completed, List<AiStep> Steps, string? FinalMessage, string? Error);

		// New records for iterative conversation
		public sealed record ConversationRequest(string Prompt, int MaxIterations = 5);

		public sealed record ConversationResponse(
			string? ConversationId,
			bool Completed, 
			List<AiStep> AllSteps, 
			string? Message, 
			string? Question,
			string? Error);

		[HttpPost("postMessage")]
		public async Task<ActionResult<ConversationResponse>> PostMessageAsync([FromBody] ConversationRequest req, CancellationToken ct)
		{
			if (string.IsNullOrWhiteSpace(req.Prompt)) 
				return BadRequest("Prompt required");

			try
			{
				var result = await _orchestrator.RunAsync(req.Prompt, req.MaxIterations, ct);
				var conversationId = Guid.NewGuid().ToString();

				var steps = result.Steps.Select(s => new AiStep(s.Step, s.Action, s.Tool, s.ArgumentsJson, s.ToolResult, s.Notes)).ToList();

				// Determine response based on the result
				string? question = null;
				string? message = result.FinalMessage;

				// If the last step was a request for info, extract the question
				var lastStep = steps.LastOrDefault();
				if (lastStep?.Action == "request_info")
				{
					question = lastStep.Notes;
					message = null;
				}

				return Ok(new ConversationResponse(
					ConversationId: conversationId,
					Completed: result.Completed,
					AllSteps: steps,
					Message: message,
					Question: question,
					Error: result.Error
				));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Start conversation failed");
				return StatusCode(500, new ConversationResponse(
					null, false, new List<AiStep>(), null, null, ex.Message));
			}
		}
	}
}
