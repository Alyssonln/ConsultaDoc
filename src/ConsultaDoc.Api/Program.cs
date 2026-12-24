using ConsultaDoc.Api.Documents;
using ConsultaDoc.Api.Questions;
using ConsultaDoc.Api.Security;
using ConsultaDoc.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetails();

// Toda escrita exige a chave de administrador.
builder.Services.AddAuthentication(AdminKeyAuthentication.SchemeName)
    .AddScheme<AdminKeyOptions, AdminKeyAuthentication>(AdminKeyAuthentication.SchemeName,
        options => options.Key = builder.Configuration[AdminKeyAuthentication.ConfigurationKey]);
builder.Services.AddAuthorization();

// CORS: só a origem de produção do front (configurada) e, em desenvolvimento, localhost em qualquer porta.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var isDevelopment = builder.Environment.IsDevelopment();
builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
    .SetIsOriginAllowed(origin =>
        allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)
        || (isDevelopment && IsLocalhost(origin)))
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// Fora de Development, um erro inesperado vira um problem+json sem detalhes internos.
if (!isDevelopment)
    app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapDocuments();
app.MapCollections();
app.MapQuestions();
app.MapSuggestedQuestions();

app.Run();

static bool IsLocalhost(string origin) =>
    Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback;
