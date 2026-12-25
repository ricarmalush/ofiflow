using MediatR;
using OfiFlow.Application.Common.Authorization;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Application.Customers.Commands.UpdateCustomer;

/// <summary>
/// Modificación de un cliente. Sustituye el bloque fiscal entero (spec 027 R6): un campo fiscal ausente borra el anterior.
/// </summary>
[RequiresPermission(Permission.CustomersWrite)]
public sealed record UpdateCustomerCommand(
    Guid Id,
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
    string? FiscalProvince = null) : IRequest
{
    // Datos personales (ADR-009): ningún valor del cliente aparece en un registro ni en un texto de depuración.
    public override string ToString() => nameof(UpdateCustomerCommand);
}
