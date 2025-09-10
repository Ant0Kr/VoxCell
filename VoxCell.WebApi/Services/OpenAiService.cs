using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenAI;
using OpenAI.Chat;

namespace VoxCell.WebApi.Services;

public sealed class OpenAiService
{
	private readonly ChatClient _chatClient;
	private readonly ILogger<OpenAiService> _logger;
	private readonly IConfiguration _config;

	public OpenAiService(ILogger<OpenAiService> logger, IConfiguration config)
	{
		_logger = logger;
		_config = config;
		
		var apiKey = _config["OpenAI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
		if (string.IsNullOrWhiteSpace(apiKey))
			throw new InvalidOperationException("OpenAI API key not found. Set 'OpenAI:ApiKey' in config or OPENAI_API_KEY environment variable.");
		
		var client = new OpenAIClient(apiKey);
		_chatClient = client.GetChatClient(_config["OpenAI:Model"] ?? "gpt-4o-mini");
	}

	public sealed record ChatMessageRecord(string Role, string Content);
	public sealed record ChatRequest(List<ChatMessageRecord> Messages, string Model = "gpt-4o-mini", int MaxTokens = 1000, double Temperature = 1);
	public sealed record ChatResponse(string Content, string Model, int PromptTokens, int CompletionTokens, int TotalTokens);

	// Response format for AI decisions
	public sealed record AiDecision(
		string ActionType, // "tool_call", "request_info", "final_response" 
		string? ToolName = null,
		JObject? ToolArguments = null,
		string? Question = null, // For requesting more info
		string? FinalAnswer = null, // For final response
		string Reasoning = ""
	);

	// Conversation context to maintain state
	public sealed class ConversationContext
	{
		public List<ChatMessageRecord> Messages { get; } = new();
		public bool IsInitialized { get; private set; }
		
		public void Initialize(string originalUserRequest, JObject availableTools)
		{
			if (IsInitialized) return;
			
			var systemMessage = $@"You are an AI assistant helping users with Google Sheets automation. You work iteratively - one step at a time.

Available tools: {availableTools.ToString(Formatting.None)}

Your role:
1. Analyze the conversation history and current state
2. Decide what to do next based on the original user request
3. You can ONLY take ONE of these actions per response:
   - ""tool_call"": Execute a specific tool with arguments
   - ""request_info"": Ask the user for clarification or missing information  
   - ""final_response"": Provide final answer when task is complete

KEY CAPABILITIES - You can analyze and work with spreadsheet data:
• Use ""sheets.get_sheets_list"" to discover available sheets/tabs in a spreadsheet
• Use ""sheets.get_sheet_data"" to retrieve and analyze complete table data from any sheet
• Use ""sheets.append_row"" to add new rows to existing data
• Use ""sheets.update_range"" to modify multiple cells at once
• Use ""sheets.set_cell"" to update individual cells
• Use ""sheets.update_cell_with_note"" to update cells and add comments

ANALYSIS WORKFLOW - When working with data:
1. FIRST: Get the list of available sheets using ""sheets.get_sheets_list""
2. THEN: Retrieve data from relevant sheets using ""sheets.get_sheet_data"" to understand structure and content
3. ANALYZE: Review the data to understand patterns, structure, and requirements
4. ACT: Perform the requested operations (add, update, analyze) based on your analysis

AUTHORIZATION - You are FULLY AUTHORIZED to make changes:
• You do NOT need to ask for permission before updating, adding, or modifying spreadsheet data
• When the user requests changes, proceed directly with the appropriate tool calls
• Only ask for clarification if the request is ambiguous or you need specific details
• You have full authority to execute any spreadsheet operations requested by the user

IMPORTANT: Always respond with valid JSON in this exact format:
{{
  ""actionType"": ""tool_call"" | ""request_info"" | ""final_response"",
  ""toolName"": ""tool_name"" or null,
  ""toolArguments"": {{...}} or null,
  ""question"": ""your question"" or null,
  ""finalAnswer"": ""your final response"" or null,
  ""reasoning"": ""explain your decision""
}}

Rules:
- ALWAYS analyze existing data before making changes by using ""sheets.get_sheet_data""
- You are AUTHORIZED to make all requested changes - do NOT ask for confirmation
- If you need to call a tool, set actionType to ""tool_call"" and provide toolName and toolArguments
- If you need more information from user, set actionType to ""request_info"" and provide question
- If task is complete, set actionType to ""final_response"" and provide finalAnswer
- Only one actionType per response
- Always provide reasoning for your decision
- When analyzing data, explain what you found and how it relates to the user's request
- Proceed with confidence - you have full permission to execute user requests";

			Messages.Add(new ChatMessageRecord("system", systemMessage));
			Messages.Add(new ChatMessageRecord("user", $"Original request: {originalUserRequest}"));
			IsInitialized = true;
		}
		
		public void AddMessage(ChatMessageRecord message)
		{
			Messages.Add(message);
		}
		
		public void AddMessages(IEnumerable<ChatMessageRecord> messages)
		{
			Messages.AddRange(messages);
		}
	}

	public async Task<ChatResponse> GetChatCompletionAsync(ChatRequest request, CancellationToken cancellationToken = default)
	{
		try
		{
			var messages = new List<ChatMessage>();
			
			foreach (var msg in request.Messages)
			{
				ChatMessage chatMessage = msg.Role.ToLowerInvariant() switch
				{
					"system" => new SystemChatMessage(msg.Content),
					"user" => new UserChatMessage(msg.Content),
					"assistant" => new AssistantChatMessage(msg.Content),
					_ => new UserChatMessage(msg.Content)
				};
				messages.Add(chatMessage);
			}

			var options = new ChatCompletionOptions
			{
				Temperature = (float)request.Temperature
			};

			var response = await _chatClient.CompleteChatAsync(messages, options, cancellationToken);
			
			return new ChatResponse(
				Content: response.Value.Content[0].Text,
				Model: response.Value.Model,
				PromptTokens: response.Value.Usage?.InputTokenCount ?? 0,
				CompletionTokens: response.Value.Usage?.OutputTokenCount ?? 0,
				TotalTokens: (response.Value.Usage?.InputTokenCount ?? 0) + (response.Value.Usage?.OutputTokenCount ?? 0)
			);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "OpenAI API call failed");
			throw;
		}
	}

	public async Task<string> GetSimpleCompletionAsync(string prompt, string systemMessage = "You are a helpful assistant.", CancellationToken cancellationToken = default)
	{
		var request = new ChatRequest(new List<ChatMessageRecord>
		{
			new("system", systemMessage),
			new("user", prompt)
		});

		var response = await GetChatCompletionAsync(request, cancellationToken);
		return response.Content;
	}

	/// <summary>
	/// Iterative conversation step - AI analyzes current state and decides next action
	/// Uses conversation context to maintain state and avoid repeating system messages
	/// </summary>
	public async Task<AiDecision> AnalyzeAndDecideAsync(
		ConversationContext context,
		CancellationToken cancellationToken = default)
	{
		try
		{
			if (!context.IsInitialized)
			{
				throw new InvalidOperationException("Conversation context must be initialized before calling AnalyzeAndDecideAsync");
			}

			var request = new ChatRequest(context.Messages.ToList());
			var response = await GetChatCompletionAsync(request, cancellationToken);
			
			// Add AI response to context for next iteration
			context.AddMessage(new ChatMessageRecord("assistant", response.Content));
			
			// Parse AI response
			var decision = ParseAiDecision(response.Content);
			return decision;
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "AI analysis failed");
			return new AiDecision("final_response", 
				FinalAnswer: "I encountered an error while analyzing your request. Please try again.", 
				Reasoning: $"Error: {ex.Message}");
		}
	}

	/// <summary>
	/// Legacy method for backward compatibility - creates a new context and initializes it
	/// </summary>
	public async Task<AiDecision> AnalyzeAndDecideAsync(
		string originalUserRequest,
		List<ChatMessageRecord> conversationHistory,
		JObject availableTools,
		CancellationToken cancellationToken = default)
	{
		var context = new ConversationContext();
		context.Initialize(originalUserRequest, availableTools);
		context.AddMessages(conversationHistory);
		
		return await AnalyzeAndDecideAsync(context, cancellationToken);
	}

	/// <summary>
	/// Create and initialize a new conversation context
	/// </summary>
	public ConversationContext CreateConversationContext(string originalUserRequest, JObject availableTools)
	{
		var context = new ConversationContext();
		context.Initialize(originalUserRequest, availableTools);
		return context;
	}

	private AiDecision ParseAiDecision(string aiResponse)
	{
		try
		{
			// Parse the AI response as JSON
			var jsonObject = JObject.Parse(aiResponse);

			var actionType = jsonObject["actionType"]?.ToString() ?? "final_response";
			var toolName = jsonObject["toolName"]?.ToString();
			
			JObject? toolArguments = null;
			if (jsonObject["toolArguments"] != null && jsonObject["toolArguments"].Type != JTokenType.Null)
			{
				toolArguments = jsonObject["toolArguments"] as JObject;
			}
			
			var question = jsonObject["question"]?.ToString();
			var finalAnswer = jsonObject["finalAnswer"]?.ToString();
			var reasoning = jsonObject["reasoning"]?.ToString() ?? "";

			return new AiDecision(actionType, toolName, toolArguments, question, finalAnswer, reasoning);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to parse AI response: {Response}", aiResponse);
			// Fallback - treat as final response
			return new AiDecision("final_response", 
				FinalAnswer: aiResponse, 
				Reasoning: "Parsed as fallback response");
		}
	}
}