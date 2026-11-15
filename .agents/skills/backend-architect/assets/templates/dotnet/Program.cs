using __RootNamespace__.Common.Extensions;
// @scaffold:module-usings

var builder = WebApplication.CreateBuilder(args);

// Shared kernel: errors, envelope, auth, permissions, audit, rate limit, CORS, health, docs.
builder.Services.AddCommonKernel(builder.Configuration);

// Feature modules (each one registers its own services).
// @scaffold:modules

var app = builder.Build();

app.UseCommonPipeline();
app.MapControllers();

app.Run();

// Makes the entry point visible to WebApplicationFactory in the test project.
public partial class Program;
