using MediatR;
using Microsoft.EntityFrameworkCore;
using OfiFlow.Application.Common.Exceptions;
using OfiFlow.Application.Common.Persistence;
using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Application.Customers.Commands.UpdateCustomer;

public sealed class UpdateCustomerCommandHandler(IApplicationDbContext dbContext) : IRequestHandler<UpdateCustomerCommand>
{
    public async Task Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(CustomerErrors.NotFound, request.Id);

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : Email.Create(request.Email);
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : PhoneNumber.Create(request.Phone);

        customer.UpdateContactInfo(request.Name, email, phone, request.Address, request.Notes);

        // El bloque fiscal se sustituye entero (R6). Los objetos de valor ya los comprobó el validador.
        var taxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : SpanishTaxId.Create(request.TaxId);
        var fiscalPostalCode = string.IsNullOrWhiteSpace(request.FiscalPostalCode) ? null : SpanishPostalCode.Create(request.FiscalPostalCode);

        customer.UpdateFiscalInfo(
            request.LegalName,
            taxId,
            request.FiscalAddressLine,
            fiscalPostalCode,
            request.FiscalCity,
            request.FiscalProvince);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
