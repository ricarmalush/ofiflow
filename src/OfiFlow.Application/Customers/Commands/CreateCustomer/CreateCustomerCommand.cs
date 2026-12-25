using MediatR;
using OfiFlow.Application.Common.Authorization;
using OfiFlow.Domain.Customers;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Application.Customers.Commands.CreateCustomer;

/// <summary>
/// Alta de un cliente. Los campos fiscales (spec 027) son opcionales: un cliente puede no tener ninguno (R1).
/// </summary>
[RequiresPermission(Permission.CustomersWrite)]
public sealed record CreateCustomerCommand(
    CustomerType Type,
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
    string? FiscalProvince = null) : IRequest<Guid>
{
    // Datos personales (ADR-009): ningún valor del cliente aparece en un registro ni en un texto de depuración.
    public override string ToString() => nameof(CreateCustomerCommand);
}
