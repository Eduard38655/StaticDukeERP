# Validación del menú de CW7

Fecha: 2026-10-30. Contrato: [SPEC 12g](../../12g-menu-cw7.md).

Revisión aprobada del filtro central de `MenuBar`: compara exactamente el `username` normalizado con `trim().toUpperCase()`, conserva `canVisit` y deja solo `/inventario/prefactura` para CW7 antes de agrupar. El rail y la navegación expandida consumen `visibleItems`; `MainLayout` reutiliza el componente en el panel móvil y conserva `onNavigate` para cerrarlo. `UserMenu` mantiene por separado cuenta, cambiar clave y cerrar sesión. No se cambiaron rutas, permisos API ni SQL.

| Validación | Resultado |
| --- | --- |
| Pruebas SSR de menú: CW7 normalizado, coincidencia exacta, otros usuarios, sesiones sin acceso y cambio de sesión | Aprobadas: 19 pruebas de `MenuBar.test.tsx`. |
| `npm run test` | Aprobado, código 0: backend 469 aprobadas y 10 omitidas de 479 (51 s); frontend 331 aprobadas en 38 archivos (8,53 s). |
| `npm run build` | Aprobado, código 0: .NET sin advertencias/errores y TypeScript/Vite/PWA/IIS completos; aviso previo de bundle mayor de 500 KB. |
| `npm run lint:web` | Aprobado, código 0, con advertencias previas. |

Cobertura: inspección de componentes y pruebas SSR; no se probaron navegador, interacción táctil ni tamaños de pantalla reales. El filtro visual no agrega bloqueos a la navegación por URL ni a la API.

Resultado: alcance de SPEC 12g validado por revisión estática y pruebas SSR, sin defectos bloqueantes conocidos. No se ejecutaron escrituras SQL ni se cambiaron datos de usuarios.
