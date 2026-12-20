using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Exceptions;

namespace RestaurantPOS.Api.IntegrationTests;

public sealed class SamplePayload
{
    public string? Name { get; set; }
}

public sealed class SamplePayloadValidator : AbstractValidator<SamplePayload>
{
    public SamplePayloadValidator() => RuleFor(x => x.Name).NotEmpty();
}

/// <summary>Controller solo de pruebas para disparar cada tipo de error.</summary>
[ApiController]
[AllowAnonymous]
[Route("test-errors")]
public sealed class TestErrorsController : ControllerBase
{
    [HttpGet("not-found")]
    public IActionResult NotFoundError() => throw new NotFoundException();

    [HttpGet("conflict")]
    public IActionResult ConflictError() => throw new ConflictException();

    [HttpGet("forbidden")]
    public IActionResult ForbiddenError() => throw new ForbiddenException();

    [HttpGet("unexpected")]
    public IActionResult UnexpectedError() => throw new InvalidOperationException("boom");

    [HttpPost("validate")]
    public IActionResult Validate(SamplePayload payload) => Ok(payload);
}

