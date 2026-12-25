namespace OfiFlow.Application.Customers;

/// <summary>
/// El bloque fiscal de un cliente (spec 027). Lo ve solo quien tiene <c>Customers.ReadFiscal</c>.
/// </summary>
public sealed record CustomerFiscalDto(
    string? LegalName,
    string? TaxId,
    string? FiscalAddressLine,
    string? FiscalPostalCode,
    string? FiscalCity,
    string? FiscalProvince)
{
    // Datos personales (ADR-009): el NIF y el domicilio nunca aparecen en un texto de depuración.
    public override string ToString() => nameof(CustomerFiscalDto);
}
