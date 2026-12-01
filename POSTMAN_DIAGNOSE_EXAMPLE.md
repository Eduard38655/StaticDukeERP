# 📲 EJEMPLO POSTMAN - RUTA DE DIAGNÓSTICO

## Solicitud 1: GET Todos los Empleados

```
Method: GET
URL: http://localhost:5000/api/users/diagnose
Headers: (ninguno necesario)
Body: (vacío)
```

**Click en "Send"**

---

## Respuesta Esperada (Ejemplo)

```json
{
  "message": "Se encontraron 3 empleados",
  "success": true,
  "totalEmployees": 3,
  "data": [
    {
      "EmployeeCode": 1,
      "Username": "admin",
      "Password": "admin123",
      "UsernameLength": 5,
      "PasswordLength": 8,
      "TrimmedUsername": "admin",
      "TrimmedPassword": "admin123",
      "Role": "ADMIN"
    },
    {
      "EmployeeCode": 2,
      "Username": "usuario",
      "Password": "1234",
      "UsernameLength": 7,
      "PasswordLength": 4,
      "TrimmedUsername": "usuario",
      "TrimmedPassword": "1234",
      "Role": "USER"
    },
    {
      "EmployeeCode": 3,
      "Username": "gerente",
      "Password": "pass456",
      "UsernameLength": 7,
      "PasswordLength": 7,
      "TrimmedUsername": "gerente",
      "TrimmedPassword": "pass456",
      "Role": "MANAGER"
    }
  ]
}
```

---

## Solicitud 2: Probar Login con Datos de Diagnóstico

Ahora toma un usuario de la respuesta anterior, por ejemplo: **"admin" / "admin123"**

```
Method: POST
URL: http://localhost:5000/api/users/login
Headers: 
  - Content-Type: application/json
Body (raw JSON):
{
  "username": "admin",
  "password": "admin123"
}
```

**Click en "Send"**

---

## Respuesta Si Funciona ✅

```json
{
  "message": "Inicio de sesión exitoso.",
  "success": true,
  "user": {
    "usuario": {
      "employeeCode": 1,
      "userName": "admin"
    },
    "permisos": [
      {
        "permisoId": 1,
        "descriptionSection": "PRODUCTOS",
        "section": "inventario",
        "canEdit": true,
        "canDelete": true,
        "canCreate": true,
        "role": "ADMIN"
      }
    ]
  }
}
```

---

## Respuesta Si Falla ❌

```json
{
  "message": "El usuario o la contraseña son incorrectos.",
  "success": false
}
```

---

## 🔍 Debugging Tips

### Si el login falla:
1. Vuelve a llamar a `/api/users/diagnose`
2. Verifica que el usuario que intentaste existe en la lista
3. Compara el username y password EXACTAMENTE como aparece
4. Si tiene espacios, verifica si es en `Username` o `TrimmedUsername`
5. Prueba con el valor `TrimmedUsername` y `TrimmedPassword`

### Si el username existe pero password no coincide:
- Usuarios y contraseñas son case-sensitive (mayúsculas/minúsculas importan)
- Puede haber espacios ocultos (compara con `UsernameLength` y `PasswordLength`)
- La contraseña quizás esté encriptada (mostraremos cómo manejar eso)

---

## 🎯 Flujo Completo

```
┌─────────────────────────────────────┐
│ 1. GET /api/users/diagnose          │
│    Ver todos los empleados          │
└──────────────┬──────────────────────┘
               │
               ↓
┌─────────────────────────────────────┐
│ 2. Selecciona un usuario            │
│    Copia Username y Password        │
└──────────────┬──────────────────────┘
               │
               ↓
┌─────────────────────────────────────┐
│ 3. POST /api/users/login            │
│    Con los datos del paso 2         │
└──────────────┬──────────────────────┘
               │
               ↓
       ¿Funciona? 
      /          \
    SÍ ✅       NO ❌
    |             |
    |             └─→ Revisa espacios, 
    |                mayúsculas, TRIM
    |
    └─→ ¡Excelente!
        Ya sabes que funcionan los datos
```

---

¡**Ahora tienes total visibilidad!** 🎉
