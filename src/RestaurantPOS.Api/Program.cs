using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Api.Filters;
using RestaurantPOS.Api.Localization;
using RestaurantPOS.Api.Middleware;
using RestaurantPOS.Application;
using RestaurantPOS.Application.Resources;
using RestaurantPOS.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddLocalization();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services
    .AddControllers(options => options.Filters.Add<ValidationFilter>())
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

builder.Services.AddOpenApi();

var app = builder.Build();

// La cultura debe fijarse antes del handler de errores para que los ProblemDetails salgan localizados.
app.UseAppLocalization();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;

