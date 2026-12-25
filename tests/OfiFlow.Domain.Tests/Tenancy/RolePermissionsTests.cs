using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Domain.Tests.Tenancy;

/// <summary>
/// La matriz de permisos de la spec 008 como especificación ejecutable: cada celda de la tabla
/// aprobada se comprueba contra <see cref="RolePermissions"/>. Si alguien cambia un permiso en el
/// código sin cambiar la spec (o al revés), falla un test con el rol y el permiso concretos.
/// </summary>
public class RolePermissionsTests
{
    // Copia literal de la matriz aprobada en la spec 008, escrita aparte de la tabla de producción
    // a propósito: dos copias independientes que tienen que coincidir. X = permitido, - = denegado.
    private static readonly TenantRole[] Columns =
        [TenantRole.Owner, TenantRole.Admin, TenantRole.Manager, TenantRole.Employee, TenantRole.Technician];

    private static readonly string[] SpecMatrix =
    [
        //                  Owner Admin Manager Employee Technician
        "CustomersRead      X     X     X       X        X",
        "CustomersWrite     X     X     X       X        -",
        "CustomersDelete    X     X     -       -        -",
        // Spec 027 R8: ver el bloque fiscal de un cliente lo tienen quienes emiten documentos. Un Technician lee al cliente, pero sin esos campos.
        "CustomersReadFiscal X X    X       X        -",
        "JobsRead           X     X     X       X        X",
        "JobsWrite          X     X     X       X        -",
        "JobsAssign         X     X     X       -        -",
        // Spec 020: programar es una acción distinta de asignar, aunque hoy la tengan los mismos roles. Quien da las citas es quien gestiona.
        "JobsSchedule       X     X     X       -        -",
        "JobsCancel         X     X     X       -        -",
        "JobsExecute        X     X     X       -        X",
        // Añadidas por la spec 009: el Manager ve quién hay (para asignar), pero no gestiona usuarios.
        "UsersRead          X     X     X       -        -",
        "UsersManage        X     X     -       -        -",
        // Añadida por la spec 010: todos los roles gestionan el segundo factor de su PROPIA cuenta.
        "MfaManage          X     X     X       X        X",
        // Añadida por la spec 012: todos los roles ven los datos de su PROPIA cuenta, su empresa y su rol (GET /account/me).
        "AccountRead        X     X     X       X        X",
        // Añadida por la spec 014: todos los roles cierran todas las sesiones de su PROPIA cuenta (solo quita acceso, nunca lo da).
        "AccountCloseSessions X   X     X       X        X",
        // Añadida por la spec 019: todos los roles cambian su PROPIA contraseña estando dentro (con la actual, y el código del segundo factor si lo tienen).
        "AccountChangePassword X  X     X       X        X",
        // Spec 023: preparar presupuestos (ver y escribir) es del personal de oficina; COMPROMETER un precio (enviar, aceptar, rechazar) es de quien gestiona, igual que programar un trabajo.
        // Un Technician no tiene ninguno: los precios son información comercial (D11).
        "QuotesRead         X     X     X       X        -",
        "QuotesWrite        X     X     X       X        -",
        "QuotesIssue        X     X     X       -        -",
        // Spec 024: el perfil fiscal lo ven quienes preparan documentos (necesitan saber qué datos llevarán) y lo modifican solo Owner y Admin (son datos legales; el NIF de un autónomo es su DNI).
        "CompanyRead        X     X     X       X        -",
        "CompanyManage      X     X     -       -        -"
    ];

    public static TheoryData<TenantRole, Permission, bool> Cells()
    {
        var data = new TheoryData<TenantRole, Permission, bool>();

        foreach (var row in SpecMatrix)
        {
            var parts = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var permission = Enum.Parse<Permission>(parts[0]);

            for (var column = 0; column < Columns.Length; column++)
            {
                data.Add(Columns[column], permission, parts[column + 1] == "X");
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void EveryCell_MatchesTheApprovedMatrix(TenantRole role, Permission permission, bool expected)
    {
        Assert.Equal(expected, RolePermissions.Has(role, permission));
    }

    [Fact]
    public void TheApprovedMatrix_CoversEveryPermissionAndEveryRole()
    {
        // Sin esto, añadir un permiso o un rol nuevo dejaría la matriz de arriba incompleta y los
        // tests pasarían sin comprobar nada de lo nuevo.
        var permissionsInMatrix = SpecMatrix.Select(row => Enum.Parse<Permission>(row.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]));

        Assert.Equal(Enum.GetValues<Permission>().Order(), permissionsInMatrix.Order());
        Assert.Equal(Enum.GetValues<TenantRole>().Order(), Columns.Order());
    }

    [Fact]
    public void EveryRole_HasARowInTheTable()
    {
        var missing = Enum.GetValues<TenantRole>().Except(RolePermissions.DeclaredRoles).ToList();

        Assert.True(missing.Count == 0,
            $"Estos roles no tienen fila en RolePermissions y no podrían hacer nada: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Owner_HasEveryPermission()
    {
        var missing = Enum.GetValues<Permission>().Where(p => !RolePermissions.Has(TenantRole.Owner, p)).ToList();

        Assert.True(missing.Count == 0,
            $"Owner debe tener todos los permisos (spec 008 R3). Le faltan: {string.Join(", ", missing)}");
    }

    [Fact]
    public void EveryPermission_IsGrantedToAtLeastOneRole()
    {
        var orphans = Enum.GetValues<Permission>()
            .Where(p => !Enum.GetValues<TenantRole>().Any(role => RolePermissions.Has(role, p)))
            .ToList();

        Assert.True(orphans.Count == 0,
            $"Estos permisos no los tiene ningún rol, así que nadie podría ejecutar la operación: {string.Join(", ", orphans)}");
    }

    [Fact]
    public void ARoleOutsideTheEnum_HasNoPermissions()
    {
        // Fail-closed: un valor que no es un rol (un token manipulado, un rol nuevo sin declarar) no puede nada.
        var unknown = (TenantRole)999;

        Assert.Empty(RolePermissions.For(unknown));
        Assert.All(Enum.GetValues<Permission>(), permission => Assert.False(RolePermissions.Has(unknown, permission)));
    }

    [Fact]
    public void ThePermissionSets_CannotBeModifiedFromOutside()
    {
        var set = (ISet<Permission>)RolePermissions.For(TenantRole.Technician);

        Assert.Throws<NotSupportedException>(() => set.Add(Permission.CustomersDelete));
        Assert.False(RolePermissions.Has(TenantRole.Technician, Permission.CustomersDelete));
    }

    [Fact]
    public void EveryRoleThatCanReadQuotesCanAlsoReadTheCompanyProfile()
    {
        // Spec 025 R11, D6: el PDF de un presupuesto enseña los datos fiscales de la empresa y lo descarga quien tiene Quotes.Read, sin permiso propio. Es seguro solo mientras todo rol que lee
        // presupuestos pueda ver esos datos de todas formas: si un rol perdiera Company.Read y conservara Quotes.Read, el PDF se los enseñaría. Este test lo impide.
        var readers = Enum.GetValues<TenantRole>().Where(role => RolePermissions.Has(role, Permission.QuotesRead)).ToList();

        Assert.Equal(
            [TenantRole.Owner, TenantRole.Admin, TenantRole.Manager, TenantRole.Employee],
            readers);
        Assert.All(readers, role => Assert.True(RolePermissions.Has(role, Permission.CompanyRead), $"{role} lee presupuestos pero no los datos de la empresa."));
    }

    [Fact]
    public void EveryRoleThatCanMailAQuote_CanReadQuotesAndTheCompanyData()
    {
        // Spec 026 R16, D7: mandar un presupuesto por correo exige Quotes.Issue y manda un PDF con los datos fiscales de la empresa. Quien lo manda tiene que poder leer el presupuesto y esos datos de todas
        // formas: si un rol conservara Quotes.Issue y perdiera Quotes.Read o Company.Read, mandaría a un tercero lo que no puede ver.
        var issuers = Enum.GetValues<TenantRole>().Where(role => RolePermissions.Has(role, Permission.QuotesIssue)).ToList();

        Assert.Equal([TenantRole.Owner, TenantRole.Admin, TenantRole.Manager], issuers);
        Assert.All(issuers, role => Assert.True(RolePermissions.Has(role, Permission.QuotesRead), $"{role} compromete presupuestos pero no los lee."));
        Assert.All(issuers, role => Assert.True(RolePermissions.Has(role, Permission.CompanyRead), $"{role} compromete presupuestos pero no ve los datos de la empresa."));
    }
}
