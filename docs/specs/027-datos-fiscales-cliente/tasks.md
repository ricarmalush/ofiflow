# Tasks — 027-datos-fiscales-cliente

**Spec relacionada:** [./spec.md](./spec.md)
**ADR relacionadas:** [ADR-012](../../adr/ADR-012-autorizacion-rbac.md) (el permiso nuevo y la matriz), [ADR-027](../../adr/ADR-027-perfil-fiscal-empresa.md) (de donde salen `SpanishTaxId` y `SpanishPostalCode`), [ADR-002](../../adr/ADR-002-multi-tenancy.md) (aislamiento por empresa), [ADR-006](../../adr/ADR-006-persistencia-domain-events.md) (entidades y `Guid`), [ADR-009](../../adr/ADR-009-seguridad-base.md) (datos personales y registro), [ADR-011](../../adr/ADR-011-errores-codigos-diccionario.md) (códigos de error), [ADR-024](../../adr/ADR-024-segundo-factor-obligatorio.md) (la puerta se aplica sola) y la nueva **ADR-030** («Datos fiscales del cliente»)
**Estado general:** Pendiente

---

## Convención

- Cada tarea completable y verificable en una sesión.
- Se marca `[x]` solo cuando cumple la Definición de «Done»: compila, tests en verde, mutaciones detectadas, comprobado en vivo y manual al día.
- **Nivel de riesgo de las pruebas: medio.** El algoritmo del NIF ya está probado (89 casos fijos de la spec 024) y aquí se **reutiliza sin tocarlo**, así que el riesgo no está ahí. Está en dos sitios nuevos: **que el bloque fiscal se omita de verdad** para quien no tiene el permiso (una fuga de un DNI es el peor fallo posible de esta spec) y **la regla de todo o nada** del domicilio. Se aplica: la matriz de permisos en los cinco roles con control positivo, la omisión comprobada campo a campo, el listado sin bloque fiscal, el aislamiento entre empresas y que ningún valor llega al registro. Las mutaciones se hacen sobre lo que decide.
- Las mutaciones se hacen a mano sobre el código real, con copia de seguridad y **`touch` al restaurar**; solo cuenta como «detectada» una con tests en rojo (`[FAIL]`); un test colgado o un error de compilación no cuentan. Los guiones van **en ficheros**.
- Las suites se lanzan **por proyecto, una detrás de otra**.
- Verificación en vivo con la receta de siempre (base desechable, API real, dos empresas, los cinco roles, TOTP; en el bloque 3 `ng serve` y el navegador).
- **Orden de entrega:** el backend **puede fusionarse solo**: solo añade columnas opcionales y un permiso. Ningún dato existente cambia y ninguna operación deja de funcionar.

---

## Bloques

### Bloque 1 — El dominio y la persistencia (Domain + Application + Infrastructure)

- [x] **`Customer`: los seis campos nuevos** (`LegalName?`, `TaxId?`, `FiscalAddressLine?`, `FiscalPostalCode?`, `FiscalCity?`, `FiscalProvince?`) con sus cotas como constantes (fuente única para dominio, validador y EF). Reutiliza `SpanishTaxId` y `SpanishPostalCode` **sin modificarlos**.
- [x] **`Customer.UpdateFiscalInfo(...)`**, o la ampliación de `UpdateContactInfo`, decidido al implementar: las invariantes viven en el dominio (**R4, todo o nada** del domicilio; los límites; un opcional vacío es `null` y el texto va recortado). El dominio recibe los objetos de valor **ya construidos**: no puede guardar un NIF que no lo sea.
- [x] **`Customer.Create`** acepta los campos fiscales (todos opcionales) con las mismas invariantes.
- [x] **Errores y diccionario:** `customer.tax_id_invalid`, `customer.postal_code_invalid` y `customer.fiscal_address_incomplete`, los tres **de campo**, con su texto en `ErrorMessages.resx` y su caso en los tests de contrato. **Recontar el total de códigos contra el código** al cerrar (no fiarse de la estimación).
- [x] **Permiso (Domain):** `CustomersReadFiscal` en `Permission` y en `RolePermissions` con el reparto de la R8 (`Owner`, `Admin`, `Manager`, `Employee`; **`Technician` no**). **20 → 21 permisos y 100 → 105 celdas**: los tests que fijan esas cifras fallarán **a propósito**. La tabla de operaciones **no cambia** (no hay endpoints nuevos).
- [x] **Evento `1412`** en `SecurityEventIds` («datos fiscales de un cliente modificados»: rellenados o borrados; sin ningún valor). 54 → **55 eventos**, recontados contra el código.
- [x] **Persistencia:** ampliar `CustomerConfiguration` (seis columnas, longitudes desde las constantes, conversores de los objetos de valor) y la **migración `AddCustomerFiscalInfo`**, revisada a mano: seis columnas `NULL` en `Customers`, **ningún índice nuevo** (el NIF no es único, D8) y ninguna otra tabla tocada.
- [x] **Casos de uso (Application):** ampliar `CreateCustomer` y `UpdateCustomer` con los campos y su `Validator` (longitudes y forma **antes** de tocar la base; cada campo con su código). Ampliar `GetCustomer` para que **omita el bloque fiscal** sin `Customers.ReadFiscal`: la decisión se toma **en Application**, no en el endpoint. `GetCustomers` (listado) **nunca** lo incluye. El `ToString()` de los comandos y DTO con datos fiscales **no imprime sus propiedades**.
- [x] **Tests de Domain:** la regla de **todo o nada** en sus combinaciones (los tres, dos de tres en cada pareja, uno suelto, ninguno), cada límite en sus dos lados, el opcional que se borra, el texto recortado, y que un `SpanishTaxId` o un `SpanishPostalCode` inválidos **no se pueden construir**.
- [x] **Tests de Application (dobles):** crear y modificar con y sin bloque fiscal; el validador (cada cota y cada código); **la omisión del bloque** según el permiso, campo a campo; que el listado nunca lo lleva; y que ningún comando lleva una empresa.
- [x] **Tests de Infrastructure (SQL Server real):** la ida y vuelta de los seis campos (incluida la normalización del NIF), el filtro por empresa sobre clientes con datos fiscales, y que la migración deja las columnas anulables y los clientes existentes intactos.
- [x] **Mutaciones:** la regla de todo o nada invertida o relajada; cada cota; el opcional que no se borra; el permiso que falta a un rol o **sobra a `Technician`**; la omisión del bloque quitada (debe caer el test de fuga); el listado que empieza a incluirlo; el filtro por empresa quitado; el conversor del objeto de valor que no normaliza.
- [x] **[manual]** Se hace en el **bloque 4**.
- [x] [externo] Commit del bloque 1

### Bloque 2 — La API y sus pruebas de extremo a extremo (Api)

- [ ] **Los endpoints existentes ampliados** (`POST`, `PUT` y `GET /api/v1/customers/{id}`): los campos nuevos en el contrato, documentados en OpenAPI y en el `.http`. **Ningún endpoint nuevo.** La lectura mantiene su `Cache-Control: no-store` (ahora con más razón: lleva un DNI).
- [ ] **Evento `1412`** emitido cuando el bloque fiscal cambia (rellenado o borrado), y **no** cuando solo cambian los datos de contacto.
- [ ] **Escaneos de arquitectura:** ninguna petición lleva una empresa; ninguna operación se salta el filtro; ninguna operación entra en la lista cerrada del segundo factor (siguen siendo **cuatro**); toda operación declara su permiso; y **ningún valor fiscal llega al registro** (ni `ILogger`, ni consola, ni traza), con los tipos sobrescribiendo `ToString`.
- [ ] **Tests de extremo a extremo** (SQL Server real): alta y lectura con el NIF **normalizado**; cada error con su código y su `HTTP` (NIF, código postal, domicilio a medias, límites); el domicilio completo y el ausente; **la matriz de roles** con control positivo en cada permitido; **un `Technician` que lee un cliente con datos fiscales y recibe la respuesta sin esos campos** (ni presentes ni en `null`); el **listado** sin bloque fiscal para todos; un `Owner` y un `Admin` sin factor (`403 mfa.enrollment_required`); sin sesión (`401`); y **aislamiento entre dos empresas**.
- [ ] **Mutaciones** de la capa API: el permiso cambiado o quitado; la omisión deshecha en el endpoint; el listado que incluye el bloque; el `no-store` quitado; un valor fiscal registrado; el evento emitido sin cambio o con un valor dentro.
- [ ] **Comprobación en vivo** (API real, base desechable, dos empresas, los cinco roles, TOTP): alta de un cliente con NIF de cada tipo, los errores, el técnico que no ve el bloque, el aislamiento, y que el registro de la API **no contiene** el NIF ni el domicilio.
- [ ] **[manual]** Se hace en el **bloque 4**.
- [ ] [externo] Commit del bloque 2

### Bloque 3 — Frontend (`ofiflow-frontend`)

- [ ] **Modelo y servicio:** los seis campos en el modelo de cliente, el permiso `Customers.ReadFiscal` en el modelo de permisos y en `fake-account`, y las constantes de límites.
- [ ] **Validación en pantalla del NIF y del código postal** reutilizando lo que ya copió la spec 024 (`TaxIdVectors.json`): ayuda al teclear; manda siempre la API. **No se duplica el algoritmo: se reutiliza el fichero que ya existe.**
- [ ] **Sección «Datos fiscales» en la ficha del cliente:** visible solo con `Customers.ReadFiscal`, editable con `Customers.Write`; los tres campos del domicilio marcados como conjunto (si se rellena uno, se piden los otros dos, con el mismo mensaje que da la API); errores de la API **bajo su campo**.
- [ ] **Tests (Karma/Jasmine):** modelo y servicio; la validación con la tabla fija; el componente (con y sin permiso, con y sin datos, la regla de todo o nada, los errores por campo); y que **la sección no se pinta** sin el permiso.
- [ ] **Mutaciones** del frontend: la sección visible sin permiso; la edición habilitada sin `Customers.Write`; la regla de todo o nada relajada; los errores que no se pintan por campo.
- [ ] **Comprobación en el navegador:** alta con y sin datos fiscales, domicilio a medias rechazado, NIF normalizado tras guardar, y un `Technician` que **no ve la sección**.
- [ ] [externo] Commit del bloque 3

### Bloque 4 — Documentación y cierre

- [ ] **ADR-030** «Datos fiscales del cliente» (decisiones D1, D3, D5 y D6 de la spec, el modelo de amenazas y los riesgos aceptados) y anotaciones «Ampliada por» en **ADR-012** (un permiso y 105 celdas) y **ADR-027** (sus objetos de valor se reutilizan en otro contexto).
- [ ] **Manual:** capítulos afectados (modelo, permisos, API, errores, eventos, tests) y anexo; recuentos (**21 permisos, 105 celdas**, operaciones sin cambio, códigos de error y eventos) **comprobados contra el código**, no estimados.
- [ ] **Spec y tasks cerradas**, `README.md` y `docs/README.md` al día (tabla de ADR y tabla de specs).
- [ ] [externo] Commit del bloque 4, push de las dos ramas y PR (solo con orden expresa)

---

## Notas / bloqueos

- **El peor fallo posible de esta spec es una fuga**, no un error de cálculo: que el NIF de un particular acabe en la respuesta de un `Technician` o en un registro. Por eso la omisión del bloque se prueba campo a campo y se mutan las dos direcciones (quitarla y falsearla).
- **No se toca `SpanishTaxId` ni `SpanishPostalCode`.** Si al implementar hiciera falta cambiarlos, hay que parar: afectaría al perfil de la empresa (spec 024) y sus 89 casos fijos, y eso es otra decisión.
- **El `Address` actual del cliente no se migra ni se parsea.** Sigue siendo la dirección de servicio (R3). Quien ya tenga clientes verá el bloque fiscal vacío hasta que lo rellene.
- **Dependencia dura hacia la 029:** la cadena de huellas de Verifactu debe existir **antes de la primera factura real**. No se puede encadenar hacia atrás. La 028 nacerá con el punto de enganche aunque la 029 lo rellene después, y ninguna de las dos se abre a clientes hasta que la 029 esté.
- Los tres tests que fijan permisos, celdas y operaciones **fallarán a propósito** en el bloque 1: es la señal de que la matriz cambió donde debía.
