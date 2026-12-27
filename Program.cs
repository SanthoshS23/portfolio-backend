
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;
    });

// HTTP Client
builder.Services.AddHttpClient();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("DefaultCorsPolicy", policy =>
    {
        policy.WithOrigins(
                "http://localhost:3000",
                "http://127.0.0.1:3000"),
                "https://portfolio-frontend-delta-seven.vercel.app")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Database - Neon PostgreSQL
var connectionString = builder.Configuration
    .GetConnectionString("PortfolioDatabase");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "PortfolioDatabase connection string is not configured.");
}

// Register NpgsqlDataSource for direct PostgreSQL queries
builder.Services.AddSingleton(
    NpgsqlDataSource.Create(connectionString));

// Register Entity Framework Core
builder.Services.AddDbContext<api.Data.PortfolioDbContext>(
    options => options.UseNpgsql(connectionString));

// RAG services
builder.Services.AddHttpClient<api.Services.GeminiEmbeddingService>();
builder.Services.AddScoped<api.Services.VectorSearchService>();
builder.Services.AddScoped<api.Services.KnowledgeIndexer>();

// Swagger
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Portfolio API",
        Version = "v1",
        Description = "Backend API for the portfolio application"
    });
});

var app = builder.Build();

// Initialize the database before indexing or serving requests
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<api.Data.PortfolioDbContext>();

    await db.Database.EnsureCreatedAsync();
}

// One-time knowledge indexing command
if (args.Contains("--index-knowledge"))
{
    using var scope = app.Services.CreateScope();

    var indexer = scope.ServiceProvider
        .GetRequiredService<api.Services.KnowledgeIndexer>();

    await indexer.IndexAsync();

    Console.WriteLine("Knowledge indexing completed.");
    return;
}

// Swagger
app.UseSwagger();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint(
        "/swagger/v1/swagger.json",
        "Portfolio API v1");
});

// HTTPS redirection disabled for local development.
// app.UseHttpsRedirection();

// CORS
app.UseCors("DefaultCorsPolicy");

// Controllers
app.MapControllers();

app.Run();
