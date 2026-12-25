using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Domain.Tests.Customers;

/// <summary>Spec 027 R12: <c>UpdateFiscalInfo</c> dice si algo cambió, y <c>HasFiscalInfo</c> si queda algún dato fiscal.</summary>
public class CustomerFiscalChangeTests
{
    private const string ValidDni = "12345678Z";
    private const string ValidPostalCode = "28001";

    private static Customer NewCustomer() => Customer.Create(Guid.NewGuid(), CustomerType.Person, "Juan", null, null, null, null);

    [Fact]
    public void NewCustomer_HasNoFiscalInfo()
    {
        Assert.False(NewCustomer().HasFiscalInfo);
    }

    [Fact]
    public void UpdateFiscalInfo_FromEmptyToFilled_ReportsChangeAndHasFiscalInfo()
    {
        var customer = NewCustomer();

        var changed = customer.UpdateFiscalInfo("José Ruiz", SpanishTaxId.Create(ValidDni), null, null, null, null);

        Assert.True(changed);
        Assert.True(customer.HasFiscalInfo);
    }

    [Fact]
    public void UpdateFiscalInfo_WithTheSameValues_ReportsNoChange()
    {
        var customer = NewCustomer();
        customer.UpdateFiscalInfo("José Ruiz", SpanishTaxId.Create(ValidDni), "Calle Mayor 1", SpanishPostalCode.Create(ValidPostalCode), "Madrid", "Madrid");

        var changed = customer.UpdateFiscalInfo("José Ruiz", SpanishTaxId.Create(ValidDni), "Calle Mayor 1", SpanishPostalCode.Create(ValidPostalCode), "Madrid", "Madrid");

        Assert.False(changed);
    }

    [Fact]
    public void UpdateFiscalInfo_WithTheSameValuesWrittenWithSpacesAndLowerCase_ReportsNoChange()
    {
        // El NIF se normaliza al crearse el objeto de valor: el mismo NIF escrito de otra forma no es un cambio.
        var customer = NewCustomer();
        customer.UpdateFiscalInfo(null, SpanishTaxId.Create(ValidDni), null, null, null, null);

        var changed = customer.UpdateFiscalInfo(null, SpanishTaxId.Create(" 12345678z "), null, null, null, null);

        Assert.False(changed);
    }

    [Fact]
    public void UpdateFiscalInfo_ClearingAFilledBlock_ReportsChangeAndNoFiscalInfo()
    {
        var customer = NewCustomer();
        customer.UpdateFiscalInfo("José Ruiz", SpanishTaxId.Create(ValidDni), null, null, null, null);

        var changed = customer.UpdateFiscalInfo(null, null, null, null, null, null);

        Assert.True(changed);
        Assert.False(customer.HasFiscalInfo);
    }

    [Fact]
    public void UpdateFiscalInfo_WhenEmptyAndStillEmpty_ReportsNoChange()
    {
        var customer = NewCustomer();

        var changed = customer.UpdateFiscalInfo(null, null, null, null, null, null);

        Assert.False(changed);
        Assert.False(customer.HasFiscalInfo);
    }
}
