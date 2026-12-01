# ✅ PASOS PARA USAR EL NUEVO ENDPOINT

## 🔴 PASO 1: Reinicia la Aplicación

**Importante porque agregamos un método a la interfaz**

1. En Visual Studio → **Debug** → **Stop Debugging** (o Shift+F5)
2. Espera a que se cierre completamente
3. Limpia la compilación:
   - **Build** → **Clean Solution**
4. Reconstruye:
   - **Build** → **Rebuild Solution**
5. Inicia debug nuevamente:
   - **Debug** → **Start Debugging** (F5)

---

## 🟡 PASO 2: Abre Postman (o tu cliente REST)

- **Windows**: 
  ```
  https://www.postman.com/downloads/
  ```
  O usa Windows Terminal con curl

---

## 🟢 PASO 3: Llama al nuevo endpoint

### Opción A: Postman

1. **New Request** (o CTRL+Alt+N)
2. Cambia a **GET**
3. Pega URL: `http://localhost:5000/api/users/diagnose`
4. Click **Send**
5. Verás alla lista de empleados en JSON

### Opción B: cURL en Terminal

```powershell
curl -X GET "http://localhost:5000/api/users/diagnose" -H "accept: application/json"
```

### Opción C: Browser
Simplemente escribe en la barra de direcciones:
```
http://localhost:5000/api/users/diagnose
```

---

## 🔵 PASO 4: Analiza la Respuesta

Deberías ver algo como:

```json
{
  "message": "Se encontraron X empleados",
  "success": true,
  "totalEmployees": X,
  "data": [
    {
      "EmployeeCode": 1,
      "Username": "admin",
      "Password": "password123",
      "UsernameLength": 5,
      "PasswordLength": 11,
      "TrimmedUsername": "admin",
      "TrimmedPassword": "password123",
      "Role": "admin"
    }
  ]
}
```

---

## 🟣 PASO 5: Prueba Login con esos Datos

Copia el `Username` y `Password` de la respuesta anterior.

**En Postman:**
1. **New Request** (CTRL+Alt+N)
2. Cambia a **POST**
3. Pega URL: `http://localhost:5000/api/users/login`
4. Tab **Headers**: Agreg`"Content-Type": "application/json"`
5. Tab **Body** → **raw** → pega:
```json
{
  "username": "admin",
  "password": "password123"
}
```
6. Click **Send**

**En cURL:**
```powershell
curl -X POST "http://localhost:5000/api/users/login" `
  -H "Content-Type: application/json" `
  -d '{"username":"admin","password":"password123"}'
```

---

## ✅ RESULTADO ESPERADO

### Si Funciona ✅
```json
{
  "message": "Inicio de sesión exitoso.",
  "success": true,
  "user": { ... }
}
```

### Si No Funciona ❌
```json
{
  "message": "El usuario o la contraseña son incorrectos.",
  "success": false
}
```

---

## 🔧 Troubleshooting

| Problema | Solución |
|----------|----------|
| `GET /diagnose` no existe | Reinicia la app (paso 1) |
| Respuesta vacía | No hay empleados en BD |
| Usuario existe pero login falla | Revisa UsernameLength y PasswordLength |
| Varias opciones de username | Usa la que tome el login |

---

## 📝 Ejemplo Paso a Paso en Postman

```
PASO 1: GET /api/users/diagnose
↓
RESULTADO: Ves "admin" con password "pass123"
↓
PASO 2: POST /api/users/login
        Body: {"username": "admin", "password": "pass123"}
↓
RESULTADO: "success": true
↓
¡LISTO! El login funciona con esos datos.
```

---

¡**Ahora sabes exactamente qué datos tienes en la BD!** 🎉
