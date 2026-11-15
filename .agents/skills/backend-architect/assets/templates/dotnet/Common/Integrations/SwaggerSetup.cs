using System.Reflection;
using Microsoft.OpenApi.Models;

namespace __RootNamespace__.Common.Extensions;

/// <summary>
/// OpenAPI/Swagger UI at /swagger. Needs the Swashbuckle.AspNetCore package. OFF unless Swagger:Enabled is true,
/// so documentation is never exposed on a public production host by accident. XML comments in controllers and
/// DTOs (GenerateDocumentationFile) become the descriptions.
/// </summary>
public static class SwaggerSetup
{
    public static IServiceCollection AddApiDocs(this IServiceCollection services, IConfiguration config)
    {
        if (!config.GetValue("Swagger:Enabled", false)) return services;

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "API", Version = "v1" });
            var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xml)) options.IncludeXmlComments(xml);

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = [],
            });
        });
        return services;
    }

    public static WebApplication UseApiDocs(this WebApplication app)
    {
        if (!app.Configuration.GetValue("Swagger:Enabled", false)) return app;
        app.UseSwagger();
        app.UseSwaggerUI();
        return app;
    }
}
