using VoxCell.WebApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Register iterative orchestrator + MCP client
builder.Services.AddSingleton<McpProcessClient>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<McpProcessClient>());

builder.Services.AddSingleton<IterativeAiOrchestrator>();

// Register OpenAI service
builder.Services.AddSingleton<OpenAiService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
