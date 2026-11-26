using BahiAI.Api.Services;
using BahiAI.Api.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<TallyOptions>(builder.Configuration.GetSection("Tally"));
builder.Services.AddHttpClient<TallyService>();
builder.Services.AddSingleton<DocumentStore>();
builder.Services.AddSingleton<PaddleOcrService>();
builder.Services.AddSingleton<InvoiceParserService>();
builder.Services.AddSingleton<InvoiceValidationService>();
builder.Services.AddSingleton<TallyLedgerMappingService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var app = builder.Build();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapControllers();
app.MapGet("/", () => Results.Ok(new { app = "BahiAI .NET API", status = "running", swagger = "/swagger" }));
app.Run();
