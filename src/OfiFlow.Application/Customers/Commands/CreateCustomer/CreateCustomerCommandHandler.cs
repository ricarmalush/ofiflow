using MediatR;
using OfiFlow.Application.Common.Abstractions;
using OfiFlow.Application.Common.Persistence;
using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Application.Customers.Commands.CreateCustomer;

public sealed class CreateCustomerCommandHandler(IApplicationDbContext dbContext, ITenantContext tenantContext)
    : IRequestHandler<CreateCustomerCommand, Guid>
{
    public async Task<Guid> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : Email.Create(request.Email);
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : PhoneNumber.Create(request.Phone);

        // Los objetos de valor garantizan el NIF y el código postal; el validador ya los comprobó con las mismas reglas.
        var taxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : SpanishTaxId.Create(request.TaxId);
        var fiscalPostalCode = string.IsNullOrWhiteSpace(request.FiscalPostalCode) ? null : SpanishPostalCode.Create(request.FiscalPostalCode);

        var customer = Customer.Create(
            tenantContext.TenantId,
            request.Type,
            request.Name,
            email,
            phone,
            request.Address,
            request.Notes,
            request.LegalName,
            taxId,
            request.FiscalAddressLine,
            fiscalPostalCode,
            request.FiscalCity,
            request.FiscalProvince);

        dbContext.Customers.Add(customer);
        await dbContext.SaveChangesAsync(cancellationToken);

        return customer.Id;
    }
}
