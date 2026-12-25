using MediatR;
using OfiFlow.Application.Common.Exceptions;
using OfiFlow.Application.Customers.Commands.CreateCustomer;
using OfiFlow.Application.Customers.Commands.DeleteCustomer;
using OfiFlow.Application.Customers.Commands.UpdateCustomer;
using OfiFlow.Application.Customers.Queries.GetCustomer;
using OfiFlow.Application.Customers.Queries.GetCustomers;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Api.Endpoints;

public static class CustomerEndpoints
{
    public const string Route = "/api/v1/customers";

    public static void MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).WithTags("Customers").RequireAuthorization();

        group.MapPost("/", async (CreateCustomerCommand command, ISender sender, CancellationToken cancellationToken) =>
            {
                var id = await sender.Send(command, cancellationToken);
                return Results.Created($"{Route}/{id}", new { id });
            })
            .WithName("CreateCustomer")
            .WithSummary("Crea un nuevo cliente del tenant activo.");

        group.MapGet("/{id:guid}", async (Guid id, HttpContext httpContext, ISender sender, CancellationToken cancellationToken) =>
            {
                // Puede llevar un NIF y un domicilio (spec 027): ninguna caché guarda la respuesta.
                httpContext.Response.Headers.CacheControl = "no-store";
                var customer = await sender.Send(new GetCustomerQuery(id), cancellationToken);
                // Mismo 404 que los comandos: pasa por GlobalExceptionHandler con código y mensaje (ADR-011).
                return Results.Ok(customer ?? throw new NotFoundException(CustomerErrors.NotFound, id));
            })
            .WithName("GetCustomer")
            .WithSummary("Consulta un cliente por Id.");

        group.MapGet("/", async (ISender sender, CancellationToken cancellationToken) =>
            {
                var customers = await sender.Send(new GetCustomersQuery(), cancellationToken);
                return Results.Ok(customers);
            })
            .WithName("GetCustomers")
            .WithSummary("Lista los clientes del tenant activo.");

        group.MapPut("/{id:guid}", async (Guid id, UpdateCustomerRequest request, ISender sender, CancellationToken cancellationToken) =>
            {
                // El bloque fiscal se sustituye entero (R6): un campo fiscal ausente borra el anterior.
                var command = new UpdateCustomerCommand(
                    id, request.Name, request.Email, request.Phone, request.Address, request.Notes,
                    request.LegalName, request.TaxId, request.FiscalAddressLine, request.FiscalPostalCode, request.FiscalCity, request.FiscalProvince);
                await sender.Send(command, cancellationToken);
                return Results.NoContent();
            })
            .WithName("UpdateCustomer")
            .WithSummary("Actualiza un cliente: datos de contacto y bloque fiscal (que se sustituye entero).");

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            {
                await sender.Send(new DeleteCustomerCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteCustomer")
            .WithSummary("Elimina un cliente del tenant activo.");
    }

    internal sealed record UpdateCustomerRequest(
        string Name,
        string? Email,
        string? Phone,
        string? Address,
        string? Notes,
        string? LegalName = null,
        string? TaxId = null,
        string? FiscalAddressLine = null,
        string? FiscalPostalCode = null,
        string? FiscalCity = null,
        string? FiscalProvince = null);
}
