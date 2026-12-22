using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.OpenApi;
using RestaurantPOS.Api.Filters;
using RestaurantPOS.Api.Localization;
using RestaurantPOS.Api.Middleware;
using RestaurantPOS.Api.Realtime;
using RestaurantPOS.Api.Security;
using RestaurantPOS.Application;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Resources;
using RestaurantPOS.Infrastructure;
using RestaurantPOS.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddJwtAuthentication();

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, SubUserIdProvider>();
builder.Services.AddSingleton<IRealtimeNotifier, SignalRNotifier>();

// Orígenes del cliente web. Se leen al resolver las opciones (permite sobreescribirlos en pruebas).
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<IConfiguration>((cors, configuration) =>
    cors.AddDefaultPolicy(policy => policy
        .WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

builder.Services.AddLocalization();
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
    {
        // Títulos localizados para 401/403/404 generados por el framework.
        // Los de excepciones de negocio ya vienen con su propio título.
        if (context.Exception is not null)
        {
            return;
        }

        var localizer = context.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<Messages>>();
        var key = context.ProblemDetails.Status switch
        {
            StatusCodes.Status401Unauthorized => "Error.Unauthorized",
            StatusCodes.Status403Forbidden => "Error.Forbidden",
            StatusCodes.Status404NotFound => "Error.NotFound",
            _ => null
        };
        if (key is not null)
        {
            context.ProblemDetails.Title = localizer[key];
        }
    });
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services
    .AddControllers(options => options.Filters.Add<ValidationFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        // Errores de binding/modelo con título localizado.
        options.InvalidModelStateResponseFactory = context =>
        {
            var localizer = context.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<Messages>>();
            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = localizer["Error.Validation"]
            };
            return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
        };
    });

builder.Services.AddOpenApi(options =>
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        };
        document.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }
        ];
        return Task.CompletedTask;
    }));

var app = builder.Build();

// La cultura debe fijarse antes del handler de errores para que los ProblemDetails salgan localizados.
app.UseAppLocalization();
// Antes de la redirección HTTPS y de la autorización para no romper el preflight.
app.UseCors();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();

    // Solo en desarrollo: migra, crea roles y el admin inicial (Seed:AdminEmail / Seed:AdminPassword).
    await DbInitializer.InitializeAsync(app.Services);
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<PosHub>(RealtimeEvents.HubPath, options => options.CloseOnAuthenticationExpiration = true);

app.Run();

public partial class Program;


