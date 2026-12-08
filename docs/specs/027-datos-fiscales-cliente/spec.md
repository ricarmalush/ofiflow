# Spec — 027-datos-fiscales-cliente

**Estado:** Aprobada (2026-12-08). La **D5** (el permiso `Customers.ReadFiscal`, que deja al `Technician` sin ver el bloque fiscal) está **confirmada con la persona dueña del proyecto**; el resto de decisiones se aprueban con la spec.
**Fecha:** 2026-12-08
**Bounded Context:** Customers
**Depende de:** spec 001 (el cliente), spec 024 y ADR-027 (el perfil fiscal de la empresa: de ahí salen `SpanishTaxId` y `SpanishPostalCode`), ADR-002 (aislamiento por empresa), ADR-012 y spec 008 (permisos por rol), ADR-009 (datos personales y registro), ADR-011 (códigos de error), ADR-024 (la puerta del segundo factor: se aplica sola)

> **Numeración y orden de la fase 4.** Las facturas se parten en tres specs porque facturar en España está regulado y el dominio tiene que nacer bien:
> - **027 (esta):** los datos fiscales del **destinatario**. Prerrequisito de una factura completa, igual que la 024 lo fue del PDF.
> - **028:** las **facturas**: series, numeración correlativa **sin huecos**, inmutabilidad de lo emitido y **rectificativas**.
> - **029:** **Verifactu** (RD 1007/2023 y Orden HAC/1177/2024): registro de facturación, cadena de huellas SHA-256, firma, QR y exportación o envío a la AEAT.
>
> Su ADR será la **ADR-030** (la 029 ya existe).

---

## Objetivo

Que un cliente pueda guardar **su NIF y su domicilio fiscal**, para que las facturas que OfiFlow emita (spec 028) salgan **a nombre de quien las recibe** y sean válidas.

Hoy un `Customer` tiene nombre, email, teléfono, una dirección en texto libre y notas. Una factura completa necesita además el **NIF del destinatario** y su **domicilio fiscal estructurado**. La spec 024 resolvió el lado del emisor; esta resuelve el del destinatario. **Esta spec no emite ninguna factura:** solo añade los datos, su validación y la pantalla para mantenerlos.

## Alcance — Qué SÍ incluye

Cuatro bloques, el mismo orden que la 024:

1. **Dominio y persistencia:** los campos fiscales en `Customer`, reutilizando `SpanishTaxId` y `SpanishPostalCode`, y su migración.
2. **API:** los campos nuevos en crear, modificar y leer un cliente; un permiso nuevo para **ver** el bloque fiscal; los tests de extremo a extremo y las mutaciones.
3. **Frontend:** una sección «Datos fiscales» en la ficha del cliente, visible y editable según el permiso.
4. **Documentación:** ADR-030, el manual y la spec cerrada.

## Alcance — Qué NO incluye

- **NOW (spec 028):** exigir estos datos **al emitir** una factura. Aquí son opcionales; es la factura la que decide cuándo hacen falta (R2).
- **NEXT (spec 028):** series, numeración correlativa, rectificativas e inmutabilidad.
- **NEXT (spec 029):** Verifactu.
- **LATER:** clientes **extranjeros** (NIF-IVA europeo, VIES, otros formatos de dirección y de código postal); varias direcciones por cliente (hoy la de servicio y la fiscal, y nada más); el IBAN o los datos de cobro del cliente; el régimen fiscal del destinatario (recargo de equivalencia, inversión del sujeto pasivo); un histórico de los valores anteriores.
- **NEVER:** comprobar el NIF **contra la AEAT** desde esta spec (es una integración externa con su propia decisión), y que una empresa vea los datos fiscales de los clientes de otra.
- **No cambia:** el `Address` actual del cliente, que sigue siendo la **dirección de servicio** (R3); ni los trabajos, ni los presupuestos, ni el PDF del presupuesto (que solo lleva nombre y dirección del cliente, ADR-028).

## Reglas de negocio / invariantes

**Los datos**

- **R1. Todos los campos fiscales son opcionales.** Un cliente puede no tener ninguno. No se puede exigir el NIF aquí: muchos clientes de un fontanero son particulares a los que se emite una **factura simplificada**, que no lleva el NIF del destinatario. Quien decide si falta algo es la factura (spec 028), según su tipo.
- **R2. Si se da el NIF, es válido de verdad.** Se **normaliza** y se comprueba su dígito o letra de control con el mismo algoritmo y el mismo objeto de valor que la empresa (`SpanishTaxId`, spec 024 R3). Uno que no cuadra da `400 customer.tax_id_invalid` (error de **campo**). Solo identificadores **españoles**, igual que en la 024.
- **R3. El domicilio fiscal es distinto de la dirección de servicio.** El `Address` que ya existe (texto libre, hasta 500) es **dónde se va a trabajar**. El domicilio fiscal es **estructurado** y es el que sale en la factura: `FiscalAddressLine` (hasta 200), `FiscalPostalCode` (cinco cifras, provincia 01 a 52, el mismo objeto de valor que la 024), `FiscalCity` (hasta 100) y `FiscalProvince` (hasta 100, opcional). Para un autónomo que repara una caldera en un piso de alquiler, la factura va al domicilio del propietario, no al piso.
- **R4. El domicilio fiscal es todo o nada.** O se dan `FiscalAddressLine`, `FiscalPostalCode` y `FiscalCity`, o no se da ninguno. Un domicilio a medias no sirve para una factura y es peor que ninguno: `400 customer.fiscal_address_incomplete`. `FiscalProvince` es opcional en ambos casos.
- **R5. `LegalName`, el nombre fiscal del cliente** (hasta 200, opcional): igual que la empresa factura con un nombre distinto del comercial (ADR-027 D11), un cliente puede llamarse «Bar Pepe» y facturar como «José Ruiz Díaz». Si no se da, la factura usará `Name`.
- **R6. Modificar un cliente sustituye también el bloque fiscal.** Se mantiene la forma que ya tiene `UpdateContactInfo` (spec 001): la petición lleva todos los campos y un opcional ausente **borra** el anterior.
- **R7. Texto sin espacios sobrantes y un opcional vacío es `null`**, igual que el resto del cliente.

**Quién puede y cuánto**

- **R8. Un permiso nuevo para ver el bloque fiscal: `Customers.ReadFiscal`.** Lo tienen `Owner`, `Admin`, `Manager` y `Employee`; **`Technician`, no**, exactamente el mismo reparto y el mismo motivo que `Company.Read` (ADR-027 D3): el NIF de un autónomo **es su DNI**, y quien va a cambiar un grifo no lo necesita. Quien no lo tiene recibe el cliente **sin** el bloque fiscal (los campos no aparecen), no un `403`: seguir viendo al cliente es parte de su trabajo. La matriz pasa de 20 a **21 permisos** y de 100 a **105 celdas**.
- **R9. Escribir el bloque fiscal es `Customers.Write`**, el que ya existe. No se añade un permiso de escritura aparte: quien puede dar de alta y modificar un cliente puede completar sus datos de facturación, y `Customers.Write` ya lo tienen `Owner`, `Admin`, `Manager` y `Employee`, los mismos cuatro de la R8. Un `Technician` no tiene `Customers.Write`, así que no puede escribirlos aunque lo intente.
- **R10. Todo es de la empresa del token.** Sin cambios: el filtro global ya cubre `Customer`.
- **R11. La puerta del segundo factor se aplica sola** (ADR-024): ninguna operación de clientes está en la lista cerrada.
- **R12. Un evento nuevo, `1410`** («datos fiscales de un cliente modificados»): `UserId`, `TenantId`, el `CustomerId` y si se **rellenaron** o se **borraron**. **Nunca** ningún valor: ni el NIF, ni el domicilio, ni el nombre fiscal. Ya hay 54 eventos; pasarían a **55**.

## Modelo conceptual

```
Customer (ITenantOwned, IAuditable)             -- se amplía, no se crea nada
- Id, TenantId, Type, Name, Email?, Phone?, Address?, Notes?      (ya existen)
- LegalName?                        hasta 200          nombre fiscal, si difiere de Name
- TaxId?                            SpanishTaxId       normalizado y con su control (spec 024)
- FiscalAddressLine?                hasta 200     \
- FiscalPostalCode?                 SpanishPostalCode  >  todo o nada (R4)
- FiscalCity?                       hasta 100     /
- FiscalProvince?                   hasta 100          opcional siempre
- CreatedAt, UpdatedAt                                            (ya existen)

Customer.UpdateFiscalInfo(...)       las invariantes (R2, R4) viven en el dominio
Permission + CustomersReadFiscal     roles: Owner, Admin, Manager, Employee (R8)
SecurityEventIds + CustomerFiscalInfoChanged = 1410

Endpoints: ninguno nuevo. Se amplían los de la spec 001:
POST   /api/v1/customers            crear      (Customers.Write)
PUT    /api/v1/customers/{id}       modificar  (Customers.Write)
GET    /api/v1/customers/{id}       leer       (Customers.Read; el bloque fiscal, con Customers.ReadFiscal)
GET    /api/v1/customers            listar     (sin bloque fiscal: no se necesita en una lista)

Migración AddCustomerFiscalInfo: seis columnas en Customers, todas NULL. Ninguna otra tabla cambia.
```

## Criterios de aceptación

- Dado un cliente **sin** datos fiscales, cuando alguien con `Customers.ReadFiscal` lo lee, entonces `200` con los campos fiscales en `null` (no un error, y sigue siendo un cliente normal).
- Dado un NIF, NIE o CIF **con el control equivocado**, entonces `400` de campo con `customer.tax_id_invalid` y **no cambia nada**; y con uno **válido** de cada tipo, se acepta aunque venga con espacios, guiones o minúsculas, y al leerlo vuelve **normalizado**.
- Dado un domicilio fiscal **a medias** (calle sí, ciudad no), entonces `400 customer.fiscal_address_incomplete`; dado el domicilio **completo**, se guarda; dado **ninguno** de los tres, se acepta y quedan en `null`.
- Dado un código postal de cuatro o seis cifras, con letras o de provincia 00 o 53, entonces `400 customer.postal_code_invalid`.
- Dado un cliente con datos fiscales, cuando un `Technician` lo lee, entonces `200` **sin** el bloque fiscal (los campos no aparecen en la respuesta), y nunca con valores en `null` que delaten que existen.
- Dado un `Technician`, cuando intenta modificar un cliente, entonces `403` (ya era así: no tiene `Customers.Write`).
- Dado un `Employee`, entonces **ve y escribe** el bloque fiscal.
- Dado un `PUT` con un opcional ausente, entonces el valor anterior se **borra** (R6).
- Dado un texto pasado de su límite en cualquier campo fiscal, entonces `400` de campo.
- Dado un cambio correcto del bloque fiscal, entonces queda **un** evento `1410` con `UserId`, `TenantId`, `CustomerId` y si se rellenó o se borró, y **ningún valor** en ningún registro.
- Dada una petición **sin sesión**, entonces `401`.
- Dado el **listado** de clientes, entonces **no** incluye el bloque fiscal para nadie.

Caso multi-tenant obligatorio: un usuario del Tenant A nunca lee ni modifica los datos fiscales de un cliente del Tenant B; el cliente de otra empresa sigue dando el mismo `404` que uno inexistente.

## Seguridad (ADR-009)

- **Datos personales: sí, y de los sensibles.** El **NIF de un particular es su DNI** y el domicilio fiscal es su domicilio. Se guardan en la tabla de clientes, **solo los ven quienes tengan `Customers.ReadFiscal`** en esa empresa, y **nunca** llegan a un registro, a un evento ni a un mensaje de error (el código dice «NIF no válido», no el NIF). Los comandos y los DTO que los lleven sobrescriben `ToString()` para no imprimir sus propiedades, como en la 024.
- **Autorización:** `Customers.Write` para escribir (existente) y `Customers.ReadFiscal` para ver (nuevo). El bloque fiscal se **omite** del DTO cuando falta el permiso; la decisión se toma en Application, no en el endpoint.
- **Entrada:** longitudes máximas desde una fuente única (dominio, validador y EF); NIF y código postal validados por **algoritmo**, reutilizando los objetos de valor de la 024.
- **Aislamiento:** sin cambios. `Customer` ya es `ITenantOwned` y la lista blanca de entidades globales **no** cambia.
- **SQL crudo:** ninguno.
- **Abuso:** sin endpoints nuevos ni operaciones costosas; el límite global ya aplica.
- **Enumeración:** el NIF **no es único**, ni dentro de una empresa ni entre empresas. Dos clientes pueden compartirlo (un error de tecleo, o el mismo titular dado de alta dos veces) y un índice único dejaría **averiguar** qué NIF ya existe probándolos.
- **Eventos de seguridad:** `1410` (Information), sin ningún valor.
- **Modelo de amenazas (lo importante):**
  - **Mejora:** el dato más sensible de un cliente queda **fuera del alcance del rol que más circula** (el `Technician`, que trabaja en la calle y con el móvil), sin quitarle lo que necesita para trabajar.
  - **Riesgo aceptado:** quien tenga `Customers.Write` puede **cambiar el NIF** con el que se facturará a un cliente. El evento `1410` deja **quién y cuándo**, no qué valor. Un histórico es LATER; con las facturas emitidas el dato queda congelado en la propia factura (spec 028), que es donde importa.
  - **Riesgo aceptado:** un NIF **bien formado** no es un NIF **que exista** ni que sea de esa persona: se valida el dígito de control, no la AEAT.
  - **Riesgo aceptado:** sin control de concurrencia en el cliente (gana la última escritura), igual que hoy.

## Decisiones técnicas relevantes

- **D1. Columnas en `Customer`, no una entidad aparte.** *Recomendado.* En la 024 se hizo una entidad porque `Tenant` es **global** y habría exigido una excepción en la lista blanca (ADR-027 D4). Aquí no aplica: `Customer` ya es `ITenantOwned`, la relación es 1 a 1 y siempre se leen juntos. Una tabla más sería ceremonia sin ventaja.
- **D2. Todo opcional, y es la factura la que exige.** *Recomendado.* Obligar al NIF aquí rompería el alta rápida de un cliente particular y es innecesario para una factura simplificada. La spec 028 decidirá qué exige cada tipo de factura.
- **D3. Domicilio fiscal estructurado y separado de `Address`.** *Recomendado.* `Address` es texto libre y es **dónde se trabaja**; una factura necesita campos separados y es **dónde se factura**. Mezclarlos obligaría a parsear texto libre para emitir una factura, que es justo lo que no se quiere.
- **D4. Todo o nada en el domicilio fiscal.** *Recomendado.* Un domicilio incompleto no vale para facturar y da una falsa sensación de estar listo. Se detecta al guardar, no al emitir.
- **D5. Un permiso nuevo, `Customers.ReadFiscal`, con el reparto de `Company.Read`.** *Confirmada con la persona dueña del proyecto (2026-12-08).* Es el precedente de tu propio código: la 024 excluyó al `Technician` de los datos fiscales de la empresa por el mismo motivo. La alternativa es no añadirlo y que el `Technician` vea el NIF de cada cliente, lo que ahorra un permiso y cinco celdas pero amplía quién ve un DNI.
- **D6. Omitir el bloque, no devolver `403`.** *Recomendado.* Un `Technician` tiene que seguir viendo al cliente para ir a su casa. Omitir los campos (no mandarlos en `null`) evita además que se deduzca si existen.
- **D7. Reutilizar `SpanishTaxId` y `SpanishPostalCode`.** *Recomendado.* Mismo algoritmo, mismos 89 casos fijos, mismas reglas. Si algún día se admiten clientes extranjeros, se amplía en un solo sitio.
- **D8. Sin unicidad del NIF.** *Recomendado.* Mismo razonamiento que ADR-027 D6, más uno propio: dos fichas del mismo titular son un caso real que no debe bloquear el alta.
- **D9. Un evento `1410` sin valores.** *Recomendado.* Mismo patrón que el `1409`.
- **D10. El listado no lleva el bloque fiscal.** *Recomendado.* No se necesita para elegir un cliente, y así un dato sensible no viaja en cada página de resultados.
- **D11. Orden de trabajo:** dominio y persistencia (**bloque 1**), API y pruebas de extremo a extremo (**2**), frontend (**3**) y documentación (**4**). El backend puede fusionarse solo: solo añade campos opcionales.
- **¿Requiere ADR nueva? Sí: ADR-030**, «Datos fiscales del cliente: columnas en el cliente, el bloque oculto para el técnico y el domicilio fiscal separado del de servicio», con D1, D3, D5 y D6, y anotaciones «Ampliada por» en ADR-012 (un permiso y 105 celdas) y ADR-027 (los objetos de valor se reutilizan).

## Fuera de alcance / Backlog relacionado

- Las facturas (spec 028) y Verifactu (spec 029).
- Clientes extranjeros y NIF-IVA europeo; comprobación contra la AEAT o VIES.
- Varias direcciones por cliente; IBAN y datos de cobro; régimen fiscal del destinatario.
- Un histórico de los valores fiscales anteriores.
- Un aviso en la ficha del cliente de «faltan datos para facturarle», que tiene sentido cuando exista la factura.

---

## Validación antes de aprobar

> ¿Esta funcionalidad ayuda a conseguir o mantener al primer cliente? (sección 84 del prompt maestro)

Sí, aunque de forma indirecta: es el prerrequisito de la factura, y **sin factura no hay cobro**, que es el final del flujo de valor que promete el producto. Es además la pieza más pequeña y verificable de la fase 4, igual que la 024 lo fue de la 3.
