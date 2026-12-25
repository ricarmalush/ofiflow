using System.Text.Json;
using OfiFlow.Application.Customers;

namespace OfiFlow.Application.Tests.Customers;

/// <summary>
/// Spec 027 D6: sin el permiso el campo <c>fiscal</c> no aparece en el JSON, ni siquiera como <c>null</c>, porque un <c>null</c> delataría
/// que el cliente tiene datos fiscales. Se comprueba la serialización real, no solo el valor del objeto.
/// </summary>
public class CustomerDtoSerializationTests
{
    [Fact]
    public void WithoutFiscalBlock_TheFiscalKeyIsOmittedFromTheJson()
    {
        var dto = new CustomerDto(Guid.NewGuid(), "Person", "Juan", null, null, null, null, Fiscal: null);

        var json = JsonSerializer.Serialize(dto);

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.TryGetProperty("fiscal", out _));
        Assert.False(document.RootElement.TryGetProperty("Fiscal", out _));
    }

    [Fact]
    public void WithFiscalBlock_TheFiscalKeyIsPresent()
    {
        var fiscal = new CustomerFiscalDto("José Ruiz", "12345678Z", null, null, null, null);
        var dto = new CustomerDto(Guid.NewGuid(), "Person", "Juan", null, null, null, null, fiscal);

        var json = JsonSerializer.Serialize(dto);

        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.TryGetProperty("Fiscal", out var block));
        Assert.Equal("12345678Z", block.GetProperty("TaxId").GetString());
    }
}
