# 🔍 GUÍA DE DIAGNÓSTICO - PROBLEMAS DE LOGIN

## 📌 Problema Identificado
Estás recibiendo: `"El usuario o la contraseña son incorrectos."` pero no sabes por qué.

## 🛠️ Solución Implementada

He agregado un **endpoint de diagnóstico** que te ayudará a identificar exactamente qué está pasando en la base de datos.

### ✅ Cambios realizados:

1. **UserQueries.cs**
   - Agregué `DiagnosticLoginAsync()` - Método completo de diagnóstico
   - Mejoré el logging con `LogDebugInfo()` y `LogErrorInfo()`
   - Trimeo correcto de datos antes de usarlos

2. **IUserQueries.cs**
   - Agregué la interfaz para `DiagnosticLoginAsync()`

3. **UsersController.cs**
   - Nuevo endpoint: `POST /api/users/login/diagnose`
   - Mejor validación de inputs

---

## 🚀 Cómo Usar el Diagnóstico

### Opción 1: Endpoint de Diagnóstico (RECOMENDADO)

Haz una petición POST a:
```
POST http://localhost:PUERTO/api/users/login/diagnose
Content-Type: application/json

{
  "username": "tuusuario",
  "password": "tucontraseña"
}
```

**Respuesta esperada**: Un reporte detallado que te mostrará:
- ✅ Si las tablas existen
- ✅ Cuántos registros hay
- ✅ Los primeros 5 usuarios en la BD
- ✅ Si encuentra usuarios similares al que buscas
- ✅ Si encuentra coincidencia exacta con TRIM y contraseña

---

## 🔎 Qué Buscar en la Respuesta del Diagnóstico

### Escenario 1: ✓ USUARIO ENCONTRADO
```
5. BÚSQUEDA CON TRIM (CONSULTA REAL)
─────────────────────────────────────────
✓ ¡USUARIO ENCONTRADO!
  CodEmp: 1
  Username: 'admin'
  Password: 'password123'
```
**Solución**: El login DEBE funcionar. Revisa el controlador.

### Escenario 2: ✗ No se encontró coincidencia exacta
```
5. BÚSQUEDA CON TRIM (CONSULTA REAL)
─────────────────────────────────────────
✗ No se encontró coincidencia exacta
```
**Posibles causas**:
- El username NO existe en la BD
- La contraseña NO existe
- El username tiene espacios extra (aunque usamos TRIM)
- El usuario está inactivo o borrado lógicamente

**Solución**: Verifica manualmente en SQL Server:
```sql
SELECT TOP 10 CodEmp, nomemp, claemp FROM dbo.nomdbfempleados
```

### Escenario 3: Usuarios similares encontrados
```
4. BÚSQUEDA DE USUARIOS SIMILARES
─────────────────────────────────────────
Se encontraron 3 usuario(s) similar(es):
  admin -> password123
  admin2 -> pass456
  admin_test -> test
```
**Solución**: El usuario existe pero con un nombre ligeramente diferente.
- ¿Tiene mayúsculas/minúsculas?
- ¿Tiene espacios adicionales?
- ¿Es un subconjunto del nombre?

---

## 🐛 Debugging Paso a Paso

### Paso 1: Verificar datos en BD
```sql
-- Conecta a tu BD desde SQL Server Management Studio y ejecuta:
USE TuBaseDatos;
SELECT TOP 20 
    CodEmp, 
    nomemp AS Username, 
    claemp AS Password,
    DATALENGTH(nomemp) AS UsernameLen,
    DATALENGTH(claemp) AS PasswordLen
FROM dbo.nomdbfempleados
ORDER BY CodEmp;
```

### Paso 2: Prueba el endpoint de diagnóstico
Con los datos que ves en SQL, haz:
```bash
curl -X POST http://localhost:5000/api/users/login/diagnose \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"password123"}'
```

### Paso 3: Interpreta la respuesta
- Si dice "✓ USUARIO ENCONTRADO" → El problema NO es la consulta SQL
- Si dice "✗ No se encontró" → El usuario NO existe o la contraseña NO coincide

---

## 🔐 Preguntas Importantes

1. **¿Las contraseñas están encriptadas/hasheadas?**
   - Si la BD muestra contraseñas ilegibles → Están hasheadas
   - Solución: Necesitamos cambiar la consulta para hashear el input y comparar

2. **¿Hay usuarios de prueba?**
   - Asegúrate que el usuario que intentas existe

3. **¿Quién tiene acceso a la BD?**
   - Verifica que la connection string sea correcta

---

## 📋 Checklist Final

- [ ] Ejecuté el diagnóstico
- [ ] Verifiqué manualmente en SQL que el usuario existe
- [ ] Comparé el username y password exactamente como están en la BD
- [ ] Verifiqué si hay espacios al inicio/final
- [ ] Verifiqué si es case-sensitive (mayúsculas/minúsculas)

---

## 📧 Si Aún No Funciona

Comparte conmigo:
1. La salida completa del endpoint `/api/users/login/diagnose`
2. El resultado de esta query SQL:
   ```sql
   SELECT TOP 10 CodEmp, nomemp, claemp FROM dbo.nomdbfempleados
   ```
3. El usuario y contraseña exacta que estás intentando

Con eso podré darte una solución específica. ✅
