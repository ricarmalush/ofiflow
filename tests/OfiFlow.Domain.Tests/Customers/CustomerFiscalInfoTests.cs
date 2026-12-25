using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Domain.Tests.Customers;

/// <summary>Spec 027 R4 a R7: el bloque fiscal del cliente, sus reglas de todo o nada y de recorte.</summary>
public class CustomerFiscalInfoTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    // 12345678Z es un DNI con control correcto (12345678 mod 23 = 14 → Z).
    private static readonly SpanishTaxId ValidTaxId = SpanishTaxId.Create("12345678Z");
    private static readonly SpanishPostalCode ValidPostalCode = SpanishPostalCode.Create("28001");

    private static Customer NewCustomer() =>
        Customer.Create(TenantId, CustomerType.Person, "Juan Pérez", null, null, null, null);

    [Fact]
    public void Create_WithoutFiscalData_LeavesEverythingNull()
    {
        var customer = NewCustomer();

        Assert.Null(customer.LegalName);
        Assert.Null(customer.TaxId);
        Assert.Null(customer.FiscalAddressLine);
        Assert.Null(customer.FiscalPostalCode);
        Assert.Null(customer.FiscalCity);
        Assert.Null(customer.FiscalProvince);
    }

    [Fact]
    public void Create_WithCompleteFiscalData_KeepsIt()
    {
        var customer = Customer.Create(
            TenantId, CustomerType.Person, "Juan Pérez", null, null, null, null,
            legalName: "José Ruiz Díaz",
            taxId: ValidTaxId,
            fiscalAddressLine: "Calle Mayor 1, 2º",
            fiscalPostalCode: ValidPostalCode,
            fiscalCity: "Madrid",
            fiscalProvince: "Madrid");

        Assert.Equal("José Ruiz Díaz", customer.LegalName);
        Assert.Equal(ValidTaxId, customer.TaxId);
        Assert.Equal("Calle Mayor 1, 2º", customer.FiscalAddressLine);
        Assert.Equal(ValidPostalCode, customer.FiscalPostalCode);
        Assert.Equal("Madrid", customer.FiscalCity);
        Assert.Equal("Madrid", customer.FiscalProvince);
    }

    [Fact]
    public void UpdateFiscalInfo_TaxIdAloneIsAllowed()
    {
        // R1: nada es obligatorio; un NIF sin domicilio es válido.
        var customer = NewCustomer();

        customer.UpdateFiscalInfo(null, ValidTaxId, null, null, null, null);

        Assert.Equal(ValidTaxId, customer.TaxId);
        Assert.Null(customer.FiscalAddressLine);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void UpdateFiscalInfo_AddressPartially_Throws(bool hasLine, bool hasPostalCode, bool hasCity)
    {
        // R4: el domicilio es todo o nada. Cualquier pareja o uno suelto es incompleto.
        var customer = NewCustomer();

        var exception = Assert.Throws<DomainException>(() => customer.UpdateFiscalInfo(
            null,
            null,
            hasLine ? "Calle Mayor 1" : null,
            hasPostalCode ? ValidPostalCode : null,
            hasCity ? "Madrid" : null,
            "Madrid"));

        Assert.Equal(CustomerErrors.FiscalAddressIncomplete, exception.Code);
    }

    [Fact]
    public void UpdateFiscalInfo_FullAddressWithoutProvince_Succeeds()
    {
        // R4: la provincia es opcional también con el domicilio completo.
        var customer = NewCustomer();

        customer.UpdateFiscalInfo(null, null, "Calle Mayor 1", ValidPostalCode, "Madrid", null);

        Assert.Equal("Madrid", customer.FiscalCity);
        Assert.Null(customer.FiscalProvince);
    }

    [Fact]
    public void UpdateFiscalInfo_WithAbsentOptionals_ClearsThePreviousValues()
    {
        // R6: modificar sustituye el bloque entero; un opcional ausente borra el anterior.
        var customer = Customer.Create(
            TenantId, CustomerType.Person, "Juan Pérez", null, null, null, null,
            legalName: "José Ruiz Díaz",
            taxId: ValidTaxId,
            fiscalAddressLine: "Calle Mayor 1",
            fiscalPostalCode: ValidPostalCode,
            fiscalCity: "Madrid",
            fiscalProvince: "Madrid");

        customer.UpdateFiscalInfo(null, null, null, null, null, null);

        Assert.Null(customer.LegalName);
        Assert.Null(customer.TaxId);
        Assert.Null(customer.FiscalAddressLine);
        Assert.Null(customer.FiscalPostalCode);
        Assert.Null(customer.FiscalCity);
        Assert.Null(customer.FiscalProvince);
    }

    [Fact]
    public void UpdateFiscalInfo_TrimsTextAndTurnsBlankIntoNull()
    {
        // R7: el texto va recortado y un vacío es null.
        var customer = NewCustomer();

        customer.UpdateFiscalInfo("  José Ruiz  ", null, "  Calle Mayor 1  ", ValidPostalCode, "  Madrid ", "   ");

        Assert.Equal("José Ruiz", customer.LegalName);
        Assert.Equal("Calle Mayor 1", customer.FiscalAddressLine);
        Assert.Equal("Madrid", customer.FiscalCity);
        Assert.Null(customer.FiscalProvince);
    }

    [Fact]
    public void UpdateFiscalInfo_LegalNameTooLong_Throws()
    {
        var customer = NewCustomer();
        var tooLong = new string('a', Customer.LegalNameMaxLength + 1);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            customer.UpdateFiscalInfo(tooLong, null, null, null, null, null));
    }

    [Fact]
    public void UpdateFiscalInfo_LegalNameAtTheLimit_Succeeds()
    {
        var customer = NewCustomer();
        var atLimit = new string('a', Customer.LegalNameMaxLength);

        customer.UpdateFiscalInfo(atLimit, null, null, null, null, null);

        Assert.Equal(atLimit, customer.LegalName);
    }

    [Fact]
    public void UpdateFiscalInfo_AddressLineTooLong_Throws()
    {
        var customer = NewCustomer();
        var tooLong = new string('a', Customer.FiscalAddressLineMaxLength + 1);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            customer.UpdateFiscalInfo(null, null, tooLong, ValidPostalCode, "Madrid", null));
    }

    [Fact]
    public void SpanishTaxId_WithWrongControlCharacter_CannotBeBuilt()
    {
        // R2: un NIF que no cuadra no se puede construir, así que el dominio nunca lo guarda.
        Assert.Throws<DomainException>(() => SpanishTaxId.Create("12345678A"));
    }

    [Fact]
    public void SpanishPostalCode_WithUnknownProvince_CannotBeBuilt()
    {
        // R3: la provincia 53 no existe.
        Assert.Throws<DomainException>(() => SpanishPostalCode.Create("53001"));
    }
}
