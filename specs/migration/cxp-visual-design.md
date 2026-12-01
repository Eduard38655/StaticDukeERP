# Diseño de cuentas por pagar

Fecha: 2026-10-30. Alcance: presentación de `/cuentas-x-pagar`.

## Contrato confirmado

La ruta abre Pagos de facturas y permite consultar Registro de facturas, Notas de débito y Pagos adelantados. Los contratos vigentes están en `api/cxpFinanceApi.ts`, `store/useCxpStore.ts` y `Types/cxp`; SPEC 09 sigue siendo un borrador comercial y no sustituye esos contratos.

La revisión de investigación y backend confirma que este cambio visual no necesita modificar SQL, API, reglas comerciales ni persistencia. No se infieren reglas legacy ni se declara completada su migración. Se conserva la preparación local del pago, selección de solicitud/suplidor, aplicación por factura, validaciones, permisos y consultas cancelables. No se agrega una acción de procesamiento de pagos. Las discrepancias previas de estado/saldo de registros quedan fuera del alcance.

## Presentación acordada

- Reutilizar Geist, colores de `index.css`, PageHeader, AppDialog, SearchableSelect/SlimSelect, botones y tarjetas del ERP.
- Encabezado de módulo y navegación con selección visible, foco de teclado y controles táctiles.
- Agrupar identificación del suplidor, datos del documento, medios de pago y facturas; destacar el total a aplicar sin inventar balances ni sumar monedas.
- Unificar búsquedas, tablas, estados vacíos/carga/error, paginación y detalles de notas/adelantos.
- Restringir el desplazamiento horizontal a las tablas; distribuir formularios según el ancho.

## Aceptación y QA

Mantener las cuatro secciones y el inicio en pagos; selección de suplidor/solicitud; consultas y cierre de detalle; importes, balance completo y edición manual. Verificar presentación a 390×844, 768×1024 y 1440×900 con datos sintéticos, sin información de clientes. Ejecutar `npm run test`, `npm run build` y `npm run lint:web`; registrar resultados reales y límites en el informe de QA.
