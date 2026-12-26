using System.Text.Json.Serialization;
using Attendance.API.Data;
using Attendance.API.Data.Seeders;
using Attendance.API.Middlewares;
using Attendance.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var seedDemo = args.Contains("--seed-demo");
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--seed-demo").ToArray());

builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var connection = services.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connection))
        throw new InvalidOperationException("Thiếu ConnectionStrings:DefaultConnection. Xem phần User Secrets trong README.");
    options.UseNpgsql(connection);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<DemoSeeder>();
builder.Services.AddAttendanceServices();

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    context.ProblemDetails.Extensions.TryAdd("code", context.ProblemDetails.Status == 404 ? "NOT_FOUND" : "REQUEST_ERROR");
});
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        // Parser messages expose CLR type names; the generic text set below is used instead.
        options.AllowInputFormatterExceptionMessages = false;
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Type = "about:blank",
            Title = "Dữ liệu không hợp lệ",
            Status = StatusCodes.Status400BadRequest,
            Detail = "Vui lòng kiểm tra lại các trường thông tin.",
            Extensions = { ["code"] = "VALIDATION_ERROR", ["traceId"] = context.HttpContext.TraceIdentifier },
        };
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (seedDemo) return await SeedAsync(app);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapControllers();
app.MapHealthChecks("/health");
await app.RunAsync();
return 0;

static async Task<int> SeedAsync(WebApplication app)
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("--seed-demo chỉ chạy trong môi trường Development.");
        return 1;
    }
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if ((await db.Database.GetPendingMigrationsAsync()).Any())
    {
        Console.Error.WriteLine("Còn migration chưa áp dụng. Chạy 'dotnet ef database update' trước khi seed.");
        return 1;
    }
    Console.WriteLine(await scope.ServiceProvider.GetRequiredService<DemoSeeder>().RunAsync());
    return 0;
}

public partial class Program;
