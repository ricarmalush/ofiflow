using System.Text.Json.Serialization;

namespace OfiFlow.Application.Customers;

/// <summary>
/// Un cliente tal como se devuelve. <see cref="Fiscal"/> solo viene para quien tiene <c>Customers.ReadFiscal</c> (spec 027 R8); para los demás es nulo
/// y el cliente se devuelve igual, sin el bloque.
/// </summary>
public sealed record CustomerDto(
    Guid Id,
    string Type,
    string Name,
    string? Email,
    string? Phone,
    string? Address,
    string? Notes,
    // Se omite del JSON, no se manda en null: un null delataría que el cliente tiene datos fiscales (spec 027 D6).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CustomerFiscalDto? Fiscal = null)
{
    // Datos personales (ADR-009): los contactos del cliente no se imprimen en un texto de depuración.
    public override string ToString() => nameof(CustomerDto);
}
