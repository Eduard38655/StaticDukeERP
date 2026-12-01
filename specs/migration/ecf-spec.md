# Facturación electrónica e-CF (DGII): generación, firma, bitácora y consulta

Fecha: 2026-11-05. Estado: implementado en API y web **apagado por defecto** (`Ecf:Habilitado=false`). Generación, validación y firma local verificadas contra los XML que el legacy envió a la DGII ([QA real](qa/ecf-qa-real-20261105.md)). **Nada se envió a la DGII ni a ningún servicio externo**, ni en desarrollo ni en pruebas. Actualiza [SPEC 13](../13-cumplimiento-fiscal-ncf-encf.md).

Etiquetas: **[C]** confirmado (XML legacy guardado, definición SQL o datos), **[I]** inferido (formato DGII sin muestra legacy), **[P]** pendiente.

## Cómo lo hace el legacy (solo lectura)

- FoxPro (`duke4.exe`) arma el XML, lo firma con `Librerias\xFirmaRd.dll` y lo envía con Chilkat (ActiveX). No se ejecutó ninguno de ellos.
- `xFirmaRd.dll` (.NET Framework 4.7.2, inspeccionado con REA `inspect_managed_members`, sin cargarlo): clase COM `xFirmaRd.XFirma` con `FirmarXml(rutaXml, rutaCertificado, clave, bool) : string` ("OK" o mensaje) y `Firma(XmlDocument, cert, clave)`. Agrega `FechaHoraFirma` con formato `dd-MM-yyyy hh:mm:ss` (**12 horas sin AM/PM: defecto**), firma RSA-SHA256, digest SHA-256, `Reference URI=""`, transformación enveloped, `KeyInfo/X509Data` [C].
- Los XML firmados aceptados (7 938 en `gendbfencf_respuesta.xml`) muestran C14N 2001 + enveloped en `Transforms` [C]; DukeERP reproduce ese perfil.
- Bitácora: `PA_gen_encf_respuesta` inserta en `gendbfencf_respuesta` (estado, trackid, url del timbre, mensaje, código de seguridad, fechas, XML y XML resumen) [C]; el cliente actualiza a mano `encf_estatus`, `encf_trackid`, `encf_codigo_seguridad`, `encf_fecha_firma` del documento (ventas, devoluciones, notas, registros CxC/CxP, compras, caja) [C]. `gendbfencf_log` guarda la respuesta cruda con la ruta del archivo `K:\…\Firmados\{RNC}{eNCF}.xml`; `gendbfencf_token` los JWT de sesión.
- Consulta de estatus: `pa_ncf_Consulta_Estatus` (unión de ventas, devoluciones, facturas CxC `tipreg=1`, compras `E41`, notas débito `E33 tipreg=1`, notas crédito `E34 tipreg=2 tipcre=1`, gastos menores `E43`, facturas CxP `tipreg=0`) [C].
- Configuración (`invdbfconfiguracion`): 95039 etapa (1 pre-certificación, 2 certificación, 3 producción), 95100 tipo de comprobante (2 = e-CF), 95101/95309 no enviar, **95033/95036 ruta y clave del certificado .p12 (secretos: no se leen ni se copian)**, 95034/95035 rutas de archivos [C].
- `Registro_encf_log.txt` solo registra altas de secuencias (`pa_ncf_encf_registro_secuencia`), ya migradas en el proceso 800.
- **Seguridad:** `gendbfencf_respuesta.mensaje` contiene «Token: eyJ…» y en los RFCE `trackid` es el JWT; el endpoint previo `GET /api/tax/electronic-documents` los exponía. Ahora se ocultan (`EcfRedaccion`).

## Reglas del XML (formato DGII v1.0, como lo produce el legacy)

Generales [C]: raíz `ECF` sin espacio de nombres ni declaración; fechas `dd-MM-yyyy`; importes con 2 decimales; tasa `ITBIS1 = 18` entera; `CodigoVendedor`/`CodigoInternoComprador` a 5 dígitos, `CodigoItem` a 6; textos con Ñ→N, sin tildes y solo letras, dígitos, espacio, `.` `,` `/` (cortando el original al máximo antes de depurar); emisor desde `Duke_Comun.dbo.invdbfempresas` codemp 1 (`razon_social`, `diremp`, `telefono_emisor` y `telefono_emisor2`, `emaemp`, `ZonaVenta` = `cxcdbfregiones.desreg` de `codigo_region`).

| Regla | Etiqueta |
| --- | --- |
| `FechaVencimientoSecuencia` = `Fec_Ven_Ncf`, salvo 32/34 y 9999-12-31 | C |
| `IndicadorMontoGravado 0` con montos gravados; no en 43/44/47 | C (31/34/45) / I |
| `TipoIngresos 01`; no en 41/43/47 | C / I |
| `TipoPago` 2 si `tipfac=1` (con `FechaLimitePago`=`venfac` y `TerminoPago`=`cxcdbfcondiciones.descon`), 1 si contado | C |
| `TablaFormasPago` solo contado: 1 `totefe` (monto entregado), 2 `totche` o «Transf.: X» de `notPag`, 3 `tottar`; no en 33/34 | C |
| Comprador: RNC/cédula sin guiones (omitido si no tiene 9/11 dígitos), `repcli` como contacto, dirección de la venta o del cliente (devoluciones/notas), `FechaEntrega` = emisión; sin comprador en 43 | C / I (43) |
| Totales: `MontoGravadoI1` = `totgra`; exentos dentro de 31/32/34/45 como gravado 0 % (`MontoGravadoI3`, `ITBIS3 0`, `TotalITBIS3 0.00`) | C |
| E44 (y 43/47): `MontoExento` = total, líneas indicador 4 con precio sin desglosar ITBIS | C (44) / I |
| Ítem: precio sin ITBIS = `preven/(1+tasitb/100)` si la línea tiene ITBIS; `MontoItem` = precio redondeado × cantidad − descuento; `IndicadorBienoServicio` = `tippro`; `UnidadMedida` = `coduni` tal cual | C |
| E32 < 250 000: resumen `RFCE` (sin tasas, con `MontoPeriodo` y `CodigoSeguridadeCF`); ≥ 250 000 exige RNC | C |
| Código de seguridad = 6 primeros caracteres del `SignatureValue` del ECF | C |
| `InformacionReferencia`: devolución total 1 / parcial 3 [C 22/22]; nota de crédito CxC 1 [C 7/7]; débito 3 [I]; `IndicadorNotaCredito` 0 si ≤ 30 días | C / I |
| Notas y registros sin detalle: una línea de servicio (código 1, unidad 43) con el concepto | C (notas) / I |
| E41/E47: la contraparte va en `Comprador`; retenciones por línea (`Retencion`) y `TotalITBISRetenido`/`TotalISRRetencion`; E47 usa `IdentificadorExtranjero` | I |
| URL del timbre: `ecf.dgii.gov.do/{amb}/ConsultaTimbre?…&FechaFirma=dd-MM-yyyy%20HH:mm:ss…` o `fc.dgii.gov.do/{amb}/ConsultaTimbreFC?…` (RFCE), montos con 4 decimales | C |

### Diferencias deliberadas con el legacy (defectos heredados no reproducidos)

1. **Descuentos:** el legacy envía `invdbfdetventas.mondes`/`invdbfdetdevventas.mondes`, que guarda el **porcentaje** (1 580/1 580 líneas con `mondes = pordes`), como `DescuentoMonto`; las líneas no suman los totales y la DGII responde «Aceptado Condicional». DukeERP usa `importe × % / 100` (107 E31 y 1 E34 de la QA).
2. **Notas de crédito CxC:** el legacy divide otra vez entre 1.18 el monto neto (`PrecioUnitarioItem` 3546.03 sobre gravado 4184.32). DukeERP usa el gravado (7/7).
3. **FechaHoraFirma** en 24 horas (`HH`), no `hh`.
4. Exentos en E32: el legacy a veces omitía o calculaba mal `MontoGravadoI3` (2 RFCE); DukeERP usa `totexe`.
5. Un E31 legacy con RNC de 4 dígitos («6679»): DukeERP lo omite y la validación lo marca como error (no se enviaría).

## Validación estructural (`EcfXmlValidator`)

Sin XSD (el legacy no los conserva): raíz, secciones y orden oficial de elementos, obligatorios por tipo (RNC en 31/41/45 y 32 ≥ 250 000; RNC o identificador extranjero en 44/46/47; referencia en 33/34; sin comprador en 43), formatos (e-NCF de 13 caracteres coherente con `TipoeCF`, RNC 9/11, fechas, importes ≤ 2 decimales, teléfonos `###-###-####`), longitudes, 1–1000 líneas numeradas, firma como último elemento con `FechaHoraFirma`. Incoherencias de importes (líneas vs totales con tolerancia 1.00 o 0.01 por línea; ITBIS 18 %; total) son **advertencias**. Sobre 4 496 XML legacy firmados: 1 error (el RNC «6679») y advertencias exactamente en los documentos de los defectos 1 y 2.

## Firma

`XmlDsigEcfSigner` (System.Security.Cryptography.Xml 10.0.14): C14N + enveloped, RSA-SHA256, SHA-256, `X509Data`. Certificado .p12 **fuera del repositorio** (`Ecf:Certificado:Ruta` y `Ecf:Certificado:Clave` por User Secrets o variables de entorno `Ecf__Certificado__Ruta`/`__Clave`); se carga con `EphemeralKeySet`. Sin certificado: 409 `Ecf.CertificadoNoConfigurado`. Las pruebas y el arnés usan un certificado autofirmado generado en memoria (`XmlDsigEcfSigner.EnMemoria`).

## Envío, consulta y aprobación comercial

- `IEcfGateway` (Application). `DgiiEcfHttpGateway` (Infrastructure) implementa semilla→firma→token (solo en memoria), recepción ECF (`/recepcion/api/facturaselectronicas`), recepción RFCE (`fc…/recepcionfc/api/recepcion/ecf`), consulta (`/consultaresultado/api/consultas/estado?trackid=`) y aprobación comercial (`/aprobacioncomercial/api/aprobacioncomercial`, XML `ACECF`), archivo `{RNC}{eNCF}.xml` [C nombre / I rutas: **pendiente de certificación DGII antes de activar**].
- **Solo se registra si `Ecf:Habilitado=true`** (`EcfModuleRegistration`). Apagado: no hay gateway ni escritor de bitácora en el contenedor y `send`/`status`/`commercial-approval` responden **409 «e-CF deshabilitado»** antes de leer SQL. Pruebas con dobles (`FakeGateway`, `FakeBitacora`).
- Guardas del envío: documento emitido por la empresa, no anulado, no aceptado, certificado configurado y XML firmado válido.
- Bitácora al enviar/consultar (`EcfBitacoraWriter`, solo habilitado): `PA_gen_encf_respuesta` **tal cual** + `UPDATE` de `encf_estatus` (varchar 20), `encf_trackid` (50), `encf_codigo_seguridad` (10), `encf_fecha_firma` en la tabla del origen, en transacción con `sp_getapplock` (`DukeERP:ecf:{eNCF}`). No se escriben `gendbfencf_log` ni `gendbfencf_token` (limitación documentada: el token vive en memoria). Sin estructura nueva.

## Contratos API (`ElectronicInvoicingController`, código legacy 800 [I])

| Método y ruta | Permiso |
| --- | --- |
| `GET /api/tax/ecf/configuration` → habilitado, ambiente, certificado configurado, etapa/tipo/no enviar legacy | 800 Consultar |
| `GET /api/tax/ecf/documents?desde&hasta&ncf&tipo&estatus&origen&page&pageSize` (rango ≤ 1 año; `estatus=En blanco`) | 800 Consultar |
| `GET …/documents/{origen}/{documento}` → resumen + bitácora sin tokens + configuración | 800 Consultar |
| `GET …/{origen}/{documento}/xml` → XML sin firma, RFCE, hallazgos, notas | 800 Consultar |
| `GET …/xml/download?resumen=` · `GET …/legacy-xml` (XML que guardó el legacy) | 800 Consultar |
| `POST …/sign` → firma en memoria (no guarda ni envía) | 800 Crear |
| `POST …/send` · `POST …/status` · `POST …/commercial-approval {aprobado, motivo}` | 800 Modificar; 409 si apagado |

Orígenes: `ventas`, `devoluciones`, `notas-credito`, `notas-debito`, `facturas-cxc`, `compras`, `gastos-menores`, `facturas-cxp`. Los e-CF recibidos de suplidores (E31 en compras/CxP) no se generan (409 `Ecf.NoEmitido`); solo admiten aprobación comercial.

## Web

`/NCF` → pestaña **Documentos e-CF (XML)** (`modules/ecf/EcfDocumentsPanel.tsx`, código 800): aviso de estado (apagado/activo, certificado, etapa legacy), filtros por fechas, tipo, origen y estado (`SearchableSelect`), tabla en escritorio y tarjetas en móvil, detalle con estado, Track ID, bitácora, generar y validar XML (vista con sangría), descarga del XML/RFCE sin firma y del XML legacy, firma de vista previa y **Reintentar envío / Consultar estado deshabilitados con motivo** cuando e-CF está apagado (además confirmación y bloqueo de doble envío).

## SQL usado (solo lectura salvo la bitácora habilitada)

`EcfSql.cs`: unión de `pa_ncf_Consulta_Estatus` con paginación; lecturas de `invdbfventas`/`invdbfdetventas`, `invdbfdevventas`/`invdbfdetdevventas`, `cxcdbfdebcre`, `cxcdbfregistros`, `invdbfcompras`/`invdbfdetcompras`, `cajdbfregistros`, `cxpdbfregistros`, `cxpdbfsuplidor`; maestros calificados `Duke_Comun.dbo.invdbfempresas`, `cxcdbfregiones`, `cxcdbfcondiciones`, `cxcdbfclientes`, `invdbfproductos`; `gendbfencf_respuesta` (bitácora/XML) e `invdbfconfiguracion` 95039/95100/95101/95309.

## QA

- Backend `EcfTests` (45 casos, sin SQL ni red): forma exacta E31 y RFCE, 34/44, los 10 tipos válidos, reglas de la QA real, validador, firma y verificación con certificado autofirmado (y detección de alteración), RFCE con código del ECF, URL del timbre, redacción de tokens, servicio apagado/encendido con dobles, 409 HTTP sin gateway registrado y permisos 800 por capacidad.
- Web `modules/ecf/ecf.test.ts`: filtros, estados, regla de reintento, contratos Zod y 409.
- Arnés real `scratchpad/qa2-ecf` (fases `baseline`, `lectura`, `generar`, `firmar`, `validar-legacy`, `inventario-restos`; **no existe fase de envío ni de escritura**). Resultados en el [informe QA](qa/ecf-qa-real-20261105.md): 3 377/3 496 XML idénticos al legacy y el resto solo por las diferencias deliberadas; 105/105 firmas verificadas; base sin cambios.

## Pendientes honestos

- Rutas HTTP de la DGII, semilla y aprobación comercial **sin probar** (prohibido contactar la DGII): certificar en `testecf`/`certecf` antes de `Ecf:Habilitado=true` [P].
- Tipos 33, 41, 43, 46 y 47 sin datos ni XML legacy: estructura inferida del formato DGII [I]; `OtraMoneda`, `InformacionesAdicionales`/`Transporte` (46) e impuestos adicionales no implementados [P].
- `UnidadMedida` usa `coduni` local (como el legacy), no la tabla DGII [P].
- No hay envío automático al facturar ni asignación de secuencia e-NCF desde DukeERP (lo hacen los SP de venta legacy); el envío diferido (95037) y las alertas por correo (`Pa_ncf_Email_*`) quedan fuera [P].
- `gendbfencf_log`/`gendbfencf_token` no se escriben; `duke2` sin muestras e-CF [P].
