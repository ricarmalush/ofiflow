using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OfiFlow.Api.Tests.Common;
using OfiFlow.Api.Tests.Errors;
using OfiFlow.Application.Common.Logging;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Api.Tests.Security;

/// <summary>
/// Spec 027, bloque 2, por HTTP con la API real y SQL Server real. Los datos fiscales del cliente (el NIF de un particular es su DNI) solo los ven
/// los roles con <c>Customers.ReadFiscal</c>: al resto la clave <c>fiscal</c> no aparece en la respuesta, ni siquiera como <c>null</c>. Escribirlos
/// es <c>Customers.Write</c>. Cada operación se prueba con los cinco roles del fixture.
/// </summary>
public class CustomerFiscalEndToEndTests(RolesFixture fixture) : IClassFixture<RolesFixture>
{
    private const string Collection = "/api/v1/customers";
    private const string Nif = "12345678Z";
    private const string LegalName = "José Ruiz Ortega";
    private const string Line = "Calle Secreta 9";
    private const string PostalCode = "28001";
    private const string City = "Madrid";
    private const string Province = "Madrid";

    private HttpClient Owner => fixture.ClientOf(TenantRole.Owner);

    private static object Contact(string name) =>
        new { name, email = (string?)null, phone = (string?)null, address = (string?)null, notes = (string?)null };

    private static object Fiscal(string? legalName = LegalName, string? taxId = Nif, string? line = Line, string? postalCode = PostalCode, string? city = City, string? province = Province) =>
        new { legalName, taxId, fiscalAddressLine = line, fiscalPostalCode = postalCode, fiscalCity = city, fiscalProvince = province };

    private static Dictionary<string, object?> Flat(string name, object fiscal)
    {
        var result = new Dictionary<string, object?> { ["type"] = 0, ["name"] = name };
        foreach (var property in JsonSerializer.SerializeToElement(Contact(name)).EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.ToString();
        }

        foreach (var property in JsonSerializer.SerializeToElement(fiscal).EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.ToString();
        }

        return result;
    }

    private async Task<Guid> CreateAsync(string name, object fiscal)
    {
        var response = await Owner.PostAsJsonAsync(Collection, Flat(name, fiscal));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<JsonElement> ReadAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Collection}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private List<CapturingLoggerProvider.LogEntry> FiscalEventsOf(Guid customerId) =>
        fixture.Factory.Logs.Entries
            .Where(entry => entry.EventId == SecurityEventIds.CustomerFiscalInfoChanged && entry.Message.Contains(customerId.ToString()))
            .ToList();

    [Fact]
    public async Task TheOwner_CreatesWithFiscalData_AndTheNifComesBackNormalized()
    {
        var id = await CreateAsync("Cliente normalizado", Fiscal(taxId: " 12345678z "));

        var fiscal = (await ReadAsync(Owner, id)).GetProperty("fiscal");

        Assert.Equal(Nif, fiscal.GetProperty("taxId").GetString());
        Assert.Equal(LegalName, fiscal.GetProperty("legalName").GetString());
        Assert.Equal(PostalCode, fiscal.GetProperty("fiscalPostalCode").GetString());
    }

    [Theory]
    [InlineData(TenantRole.Owner, true)]
    [InlineData(TenantRole.Admin, true)]
    [InlineData(TenantRole.Manager, true)]
    [InlineData(TenantRole.Employee, true)]
    [InlineData(TenantRole.Technician, false)]
    public async Task TheFiscalBlock_IsReturnedOnlyToTheRolesWithReadFiscal_AndOmittedForTheRest(TenantRole role, bool canSee)
    {
        var id = await CreateAsync($"Cliente para {role}", Fiscal());

        var response = await fixture.ClientOf(role).GetAsync($"{Collection}/{id}");
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<JsonElement>(raw);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // el cliente sigue viéndose: el Technician lo necesita para ir a la obra
        Assert.Equal($"Cliente para {role}", body.GetProperty("name").GetString());

        if (canSee)
        {
            Assert.Equal(Nif, body.GetProperty("fiscal").GetProperty("taxId").GetString());
        }
        else
        {
            // Ni la clave ni un null: un null delataría que hay datos fiscales (spec 027 D6). Ni el NIF ni el domicilio aparecen en ninguna parte.
            Assert.False(body.TryGetProperty("fiscal", out _));
            Assert.DoesNotContain(Nif, raw);
            Assert.DoesNotContain(Line, raw);
            Assert.DoesNotContain(LegalName, raw);
        }
    }

    [Fact]
    public async Task TheCustomerList_NeverCarriesTheFiscalBlock_ForAnyRole()
    {
        var id = await CreateAsync("Cliente del listado", Fiscal());

        foreach (var role in Enum.GetValues<TenantRole>())
        {
            var raw = await (await fixture.ClientOf(role).GetAsync(Collection)).Content.ReadAsStringAsync();
            var listed = JsonSerializer.Deserialize<JsonElement>(raw).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == id);

            Assert.False(listed.TryGetProperty("fiscal", out _), $"el listado llevó el bloque fiscal a {role}");
            Assert.DoesNotContain(Nif, raw);
        }
    }

    [Theory]
    [InlineData(TenantRole.Owner, true)]
    [InlineData(TenantRole.Admin, true)]
    [InlineData(TenantRole.Manager, true)]
    [InlineData(TenantRole.Employee, true)]
    [InlineData(TenantRole.Technician, false)]
    public async Task Writing_IsAllowedToTheRolesWithCustomersWrite_AndDeniedToTheTechnician(TenantRole role, bool allowed)
    {
        var id = await CreateAsync($"Escritura {role}", Fiscal(legalName: "Antes"));
        var edited = $"Escrito por {role} {Guid.NewGuid():N}";

        var response = await fixture.ClientOf(role).PutAsJsonAsync($"{Collection}/{id}", Flat($"Escritura {role}", Fiscal(legalName: edited)));

        if (allowed)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(edited, (await ReadAsync(Owner, id)).GetProperty("fiscal").GetProperty("legalName").GetString());
        }
        else
        {
            var problem = await Dictionary.ReadProblemAsync(response);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("auth.forbidden", problem.GetProperty("code").GetString());
            Assert.Equal("Antes", (await ReadAsync(Owner, id)).GetProperty("fiscal").GetProperty("legalName").GetString()); // no cambió nada
        }
    }

    [Fact]
    public async Task AnInvalidNif_IsRejectedWithItsCode_AndTheValueIsNeverEchoed()
    {
        var response = await Owner.PostAsJsonAsync(Collection, Flat("NIF malo", Fiscal(taxId: "12345678A")));

        var problem = await Dictionary.ReadProblemAsync(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = problem.GetProperty("errors").EnumerateArray().Single(e => e.GetProperty("field").GetString() == "TaxId");
        Assert.Equal("customer.tax_id_invalid", error.GetProperty("code").GetString());
        Assert.DoesNotContain("12345678A", problem.GetRawText());
    }

    [Fact]
    public async Task AnInvalidPostalCode_IsRejectedWithItsCode()
    {
        var response = await Owner.PostAsJsonAsync(Collection, Flat("CP malo", Fiscal(postalCode: "99999")));

        var problem = await Dictionary.ReadProblemAsync(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = problem.GetProperty("errors").EnumerateArray().Single(e => e.GetProperty("field").GetString() == "FiscalPostalCode");
        Assert.Equal("customer.postal_code_invalid", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AHalfFilledAddress_IsRejectedWithItsCode()
    {
        // Solo la dirección: el domicilio es todo o nada (R4). Esta regla vive en el validador de la API, así que el error llega sin campo.
        var response = await Owner.PostAsJsonAsync(Collection, Flat("Domicilio a medias", Fiscal(postalCode: null, city: null)));

        var problem = await Dictionary.ReadProblemAsync(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetProperty("code").GetString() == "customer.fiscal_address_incomplete");
    }

    [Fact]
    public async Task TheCustomerRead_IsNeverCached_ForAnyRole()
    {
        var id = await CreateAsync("Sin caché", Fiscal());

        foreach (var role in new[] { TenantRole.Owner, TenantRole.Technician })
        {
            var response = await fixture.ClientOf(role).GetAsync($"{Collection}/{id}");
            Assert.True(response.Headers.CacheControl?.NoStore, $"la lectura a {role} no lleva no-store");
        }
    }

    [Fact]
    public async Task FiscalEvent_IsLoggedOnlyWhenTheFiscalBlockChanges()
    {
        var id = await CreateAsync("Evento", Fiscal());
        var before = FiscalEventsOf(id).Count;

        // Solo datos de contacto: el bloque fiscal no cambia, no hay evento.
        Assert.Equal(HttpStatusCode.NoContent, (await Owner.PutAsJsonAsync($"{Collection}/{id}", Flat("Evento cambiado", Fiscal()))).StatusCode);
        Assert.Equal(before, FiscalEventsOf(id).Count);

        // Se borra el bloque: un evento, que dice «borrado».
        Assert.Equal(HttpStatusCode.NoContent, (await Owner.PutAsJsonAsync($"{Collection}/{id}", Flat("Evento cambiado", Fiscal(null, null, null, null, null, null)))).StatusCode);
        var cleared = FiscalEventsOf(id);
        Assert.Equal(before + 1, cleared.Count);
        Assert.Contains("borrado", cleared[^1].Message);

        // Se rellena otra vez: otro evento, que dice «rellenado».
        Assert.Equal(HttpStatusCode.NoContent, (await Owner.PutAsJsonAsync($"{Collection}/{id}", Flat("Evento cambiado", Fiscal()))).StatusCode);
        var filled = FiscalEventsOf(id);
        Assert.Equal(before + 2, filled.Count);
        Assert.Contains("rellenado", filled[^1].Message);
    }

    [Fact]
    public async Task FiscalEvent_NeverCarriesAFiscalValue()
    {
        var id = await CreateAsync("Evento sin valores", Fiscal());
        Assert.Equal(HttpStatusCode.NoContent, (await Owner.PutAsJsonAsync($"{Collection}/{id}", Flat("Evento sin valores", Fiscal(legalName: "Otro nombre fiscal", line: "Otra calle 3")))).StatusCode);

        var events = FiscalEventsOf(id);
        Assert.NotEmpty(events);
        foreach (var entry in events)
        {
            Assert.DoesNotContain(Nif, entry.Message);
            Assert.DoesNotContain(LegalName, entry.Message);
            Assert.DoesNotContain("Otro nombre fiscal", entry.Message);
            Assert.DoesNotContain("Otra calle 3", entry.Message);
        }
    }

    [Fact]
    public async Task AnotherCompaniesCustomer_GivesTheSameNotFound_ToEveryRoleThatReadsIt()
    {
        foreach (var role in new[] { TenantRole.Owner, TenantRole.Admin, TenantRole.Manager, TenantRole.Employee, TenantRole.Technician })
        {
            var response = await fixture.ClientOf(role).GetAsync($"{Collection}/{fixture.CustomerIdOfAnotherTenant}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task WithoutASession_TheCustomerIsNotReturned()
    {
        var response = await fixture.Anonymous.GetAsync($"{Collection}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
