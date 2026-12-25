using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OfiFlow.Application.Common.Abstractions;
using OfiFlow.Application.Common.Exceptions;
using OfiFlow.Application.Common.Logging;
using OfiFlow.Application.Common.Persistence;
using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Application.Customers.Commands.UpdateCustomer;

public sealed partial class UpdateCustomerCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUser currentUser,
    ILogger<UpdateCustomerCommandHandler> logger) : IRequestHandler<UpdateCustomerCommand>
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

        var fiscalChanged = customer.UpdateFiscalInfo(
            request.LegalName,
            taxId,
            request.FiscalAddressLine,
            fiscalPostalCode,
            request.FiscalCity,
            request.FiscalProvince);

        await dbContext.SaveChangesAsync(cancellationToken);

        // Spec 027 R12: solo si el bloque fiscal cambió (no con datos de contacto) y después de guardar. Sin ningún valor.
        if (fiscalChanged)
        {
            LogCustomerFiscalInfoChanged(logger, customer.Id, currentUser.TenantId, currentUser.UserId, customer.HasFiscalInfo ? "rellenado" : "borrado");
        }
    }

    // Solo Ids y si se rellenó o se borró: ni el NIF, ni el domicilio, ni el nombre fiscal (spec 027 R12, ADR-009).
    [LoggerMessage(EventId = SecurityEventIds.CustomerFiscalInfoChanged, Level = LogLevel.Information,
        Message = "Datos fiscales de un cliente modificados. CustomerId {CustomerId}, TenantId {TenantId}, modificado por {UserId}, accion {Action}")]
    private static partial void LogCustomerFiscalInfoChanged(ILogger logger, Guid customerId, Guid? tenantId, Guid? userId, string action);
}
