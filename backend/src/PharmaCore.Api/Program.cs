using PharmaCore.Api.Common.Logging;
using PharmaCore.Api.Common.Middleware;
using PharmaCore.Api.Extensions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddPharmaCoreLogging();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCommonServices(builder.Configuration, builder.Environment);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPlatformModule();
builder.Services.AddCors(options =>
{
    var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173";
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(frontendOrigin)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

app.UseCommonMiddleware();
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program;
