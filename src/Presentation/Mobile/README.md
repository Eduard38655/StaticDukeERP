# DukeERP Móvil

App de React Native + Expo (SDK 57, Expo Router) para el taller. Alcance:

- **Login** contra `POST /api/users/login` (cookie `DukeERP.Session` + token CSRF `X-Duke-CSRF`, igual que Web), con cambio de clave obligatorio cuando la cuenta lo exige.
- **Pre-facturas**: listar y buscar, crear, abrir, editar y cerrar (`/api/pre-invoices`). Usa los mismos catálogos que Web: `/api/vehiculos` y `/api/inventario`.

No incluye convertir a factura ni crear vehículos/clientes: eso sigue en Web.

## Correr en el celular (Expo Go)

1. Instala **Expo Go** en el teléfono (Play Store / App Store). El teléfono y la PC deben estar en la misma red Wi-Fi.
2. Levanta la API escuchando en la red (ya configurado en `launchSettings.json` y en `npm run api:run`: `http://0.0.0.0:5030`).
3. Permite el puerto 5030 en el Firewall de Windows (una sola vez, en PowerShell como administrador):

   ```powershell
   New-NetFirewallRule -DisplayName "DukeERP API 5030" -Direction Inbound -Protocol TCP -LocalPort 5030 -Action Allow -Profile Private
   ```

4. Desde la raíz del repo:

   ```bash
   npm run dev   # instala dependencias (si faltan) y arranca Expo
   ```

5. Escanea el QR con Expo Go (Android) o con la cámara (iOS).

La app usa por defecto la misma IP con la que Expo Go se conectó a Metro y el puerto 5030 (`http://<ip-de-la-pc>:5030`). Si la API corre en otra máquina, cámbialo con **Servidor → Cambiar** en la pantalla de login (se guarda en el teléfono) o fija `EXPO_PUBLIC_API_URL` en `src/Presentation/Mobile/.env` (ver `.env.example`).

Si Expo elige una IP equivocada (p. ej. la de una VPN), fíjala antes de arrancar (PowerShell):

```powershell
$env:REACT_NATIVE_PACKAGER_HOSTNAME = "<ip-wifi-de-la-pc>"; npm run mobile:start
```

## Estructura

```text
src/
├── app/                     # Rutas (Expo Router)
│   ├── _layout.tsx          # Stack + rutas protegidas por sesión
│   ├── login.tsx
│   ├── cambiar-clave.tsx
│   ├── index.tsx            # Lista de pre-facturas
│   └── prefactura/[numero].tsx  # Crear ("nueva"), ver, editar y cerrar
├── api/                     # Contratos Zod de la API (espejo de Web)
├── components/              # UI y modales de selección
├── lib/                     # Cliente HTTP, cálculos, formato, configuración
└── sesion/SesionContext.tsx
```

## Comandos

```bash
npm --prefix src/Presentation/Mobile run typecheck   # tsc --noEmit
npx expo install <paquete>                            # dentro de Mobile: versiones compatibles con el SDK
```

Los contratos se mantienen a mano con Zod, igual que en Web; si cambia un DTO de la API hay que reflejarlo en `src/api/`. El cálculo de totales (`src/lib/calculos.ts`) replica `Web/src/modules/preInvoices/preInvoiceCalculations.ts`.
