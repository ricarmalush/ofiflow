namespace OfiFlow.Domain.Tenancy;

/// <summary>
/// Lo que se puede hacer en el sistema, con el formato Entidad.Acción del documento maestro
/// (sección 16). Cada Command/Query de Application exige uno; quién lo tiene lo dice una única
/// tabla, <see cref="RolePermissions"/> (ADR-012). Añadir un permiso nuevo exige decidir qué
/// roles lo reciben: hasta entonces, ninguno lo tiene.
/// </summary>
public enum Permission
{
    /// <summary>Customers.Read: ver un cliente, listar clientes.</summary>
    CustomersRead,

    /// <summary>Customers.Write: crear y modificar clientes.</summary>
    CustomersWrite,

    /// <summary>Customers.Delete: eliminar clientes (borrado físico, irreversible: ADR-006).</summary>
    CustomersDelete,

    /// <summary>
    /// Customers.ReadFiscal: ver el bloque fiscal de un cliente (NIF, nombre fiscal y domicilio fiscal, spec 027). Sin él, el cliente se lee sin esos campos,
    /// no con un error. Lo tienen los roles que emiten documentos; el <c>Technician</c> no (R8). Escribirlo es <see cref="CustomersWrite"/> (R9).
    /// </summary>
    CustomersReadFiscal,

    /// <summary>Jobs.Read: ver un trabajo, listar trabajos.</summary>
    JobsRead,

    /// <summary>Jobs.Write: crear y modificar trabajos.</summary>
    JobsWrite,

    /// <summary>Jobs.Assign: asignar un trabajo a un TenantUser.</summary>
    JobsAssign,

    /// <summary>
    /// Jobs.Schedule: poner fecha y hora a un trabajo, reprogramarlo y quitarlo de la agenda (spec 020). Es una acción distinta de
    /// <see cref="JobsAssign"/> y de <see cref="JobsWrite"/>: compromete el tiempo de una persona y la cita con un cliente. Leer la
    /// agenda es <see cref="JobsRead"/>.
    /// </summary>
    JobsSchedule,

    /// <summary>Jobs.Cancel: cancelar un trabajo.</summary>
    JobsCancel,

    /// <summary>Jobs.Execute: iniciar y completar un trabajo.</summary>
    JobsExecute,

    /// <summary>Users.Read: ver quién forma parte de la empresa (miembros y su rol).</summary>
    UsersRead,

    /// <summary>Users.Manage: invitar, ver y revocar invitaciones, cambiar el rol de un miembro y quitarlo (spec 009).</summary>
    UsersManage,

    /// <summary>
    /// Mfa.Manage: gestionar el segundo factor <b>de la propia cuenta</b> (ver el estado, activarlo, desactivarlo,
    /// regenerar los códigos de recuperación). Lo tienen los cinco roles: no toca datos de la empresa y nadie debe
    /// depender de otro para proteger su cuenta (spec 010). Reiniciar el de otro miembro es <see cref="UsersManage"/>.
    /// </summary>
    MfaManage,

    /// <summary>
    /// Account.Read: ver los datos de la <b>propia</b> cuenta, su empresa y su rol (<c>GET /account/me</c>, spec 012). Lo tienen los
    /// cinco roles: solo cuenta a cada persona lo que ya es suyo. No es <see cref="MfaManage"/> aunque lo tengan los mismos roles: un
    /// permiso dice <i>qué se hace</i>, y ver quién soy no es gestionar el segundo factor.
    /// </summary>
    AccountRead,

    /// <summary>
    /// Account.CloseSessions: cerrar <b>todas las sesiones de la propia cuenta</b>, en todos los dispositivos
    /// (<c>DELETE /account/sessions</c>, spec 014). Lo tienen los cinco roles: la persona decide sobre sus propias credenciales y la
    /// operación solo <i>quita</i> acceso. No es <see cref="MfaManage"/> ni <see cref="AccountRead"/>: un permiso dice <i>qué se hace</i>.
    /// </summary>
    AccountCloseSessions,

    /// <summary>
    /// Account.ChangePassword: cambiar la <b>propia</b> contraseña estando dentro (<c>PUT /account/password</c>, spec 019). Lo tienen los cinco roles y solo sobre la propia cuenta: la persona sale
    /// del token, nunca de la petición. Exige además la contraseña actual (y el código del segundo factor si lo tiene), así que una sesión robada no basta. No es <see cref="MfaManage"/> ni
    /// <see cref="AccountCloseSessions"/> aunque lo tengan los mismos roles: un permiso dice <i>qué se hace</i>.
    /// </summary>
    AccountChangePassword,

    /// <summary>Quotes.Read: ver un presupuesto y listar los presupuestos (spec 023). Los precios son información comercial: el <c>Technician</c> no lo tiene (D11).</summary>
    QuotesRead,

    /// <summary>Quotes.Write: crear, modificar y eliminar <b>borradores</b> de presupuesto (spec 023). Preparar no compromete un precio: eso es <see cref="QuotesIssue"/>.</summary>
    QuotesWrite,

    /// <summary>
    /// Quotes.Issue: <b>enviar, aceptar y rechazar</b> un presupuesto (spec 023). Es la acción que compromete un precio ante un cliente, así que va aparte de
    /// <see cref="QuotesWrite"/> (el patrón de <see cref="JobsSchedule"/>): el personal de oficina prepara pero no compromete.
    /// </summary>
    QuotesIssue,

    /// <summary>
    /// Company.Read: ver el perfil fiscal de la empresa (nombre fiscal, NIF y dirección, spec 024). Lo tienen los roles que preparan documentos: quien hace un presupuesto necesita
    /// saber qué datos llevará. El <c>Technician</c> no (D3).
    /// </summary>
    CompanyRead,

    /// <summary>
    /// Company.Manage: crear y modificar el perfil fiscal (spec 024). Son los datos legales con los que se emiten los documentos, y el NIF de un autónomo es su DNI: solo <c>Owner</c> y
    /// <c>Admin</c> (D3).
    /// </summary>
    CompanyManage
}
