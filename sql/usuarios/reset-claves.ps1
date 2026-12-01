<#
.SYNOPSIS
    Resetea la clave de TODOS los usuarios en duke.dbo.nomdbfautenticacion a una
    clave temporal comun, generando un password_hash compatible con
    PasswordHashVerifier (src/Infrastructure/DukeERP.Infrastructure/Modules/Users/PasswordHashVerifier.cs).

.DESCRIPTION
    Ejecutar manualmente después de configurar-login-iis-apiduke.sql,
    usando una cuenta SQL Server o Windows con permisos de mantenimiento.

    Pasos que realiza:
      1. Compara el servidor/base del reset con la cadena "Duke" de la API publicada
         (-ApiAppSettings) y aborta si no coinciden, porque la API no veria las claves nuevas.
         Lee las cuentas existentes y los empleados que todavia no tengan cuenta.
         Usa nomusu cuando esta informado; en otro caso genera CW seguido de CodEmp.
         Valida que no haya codigos o nombres de usuario duplicados.
      2. Solicita la clave temporal dos veces (entrada oculta) sin guardarla en el archivo.
         Si no es valida o no coincide, permite ingresarla de nuevo sin abortar el script.
      3. Crea un respaldo de dbo.nomdbfautenticacion (nomdbfautenticacion_backup_<fecha>).
      4. Para cada usuario genera un salt aleatorio propio (16 bytes) y calcula:
             subkey = PBKDF2(UTF8($ClaveTemporal), salt, 100000 iter, SHA256, 32 bytes)
         y arma el hash con el formato estandar ASP.NET Core Identity v3 (big-endian),
         el mismo que ya usa el usuario CW2 y que PasswordHashVerifier.VerifyStandardIdentityHash
         acepta.
      5. Inserta las cuentas faltantes y actualiza las existentes
         (password_hash, debe_cambiar_clave=1, esta_bloqueado=0,
         intentos_fallidos=0, bloqueado_utc=NULL, version_seguridad=NEWID(),
         clave_cambiada_utc/actualizado_utc = SYSUTCDATETIME()) dentro de una transaccion.
         Antes de confirmar relee cada password_hash y lo verifica con la clave ingresada;
         si alguno no valida, revierte todo.
      6. Imprime un resumen (cuentas creadas, filas actualizadas, respaldo, base y usuarios).

    Sin parametros usa secrets.json, situado junto al PS1, para la conexion
    y el modo predeterminado. La configuracion preparada aplica los cambios.
    -Aplicar:$false permite simular sin escribir datos.

.EXAMPLE
    .\reset-claves.ps1
    Usa secrets.json y solo solicita la clave temporal para los usuarios del ERP.

.EXAMPLE
    .\reset-claves.ps1 -Servidor 'SERVIDOR_PRODUCCION'
    Simula la carga y el reset, sin escribir datos.

.EXAMPLE
    .\reset-claves.ps1 -Servidor 'SERVIDOR_PRODUCCION' -Aplicar
    Carga las cuentas faltantes y resetea las claves en una misma transaccion.

.EXAMPLE
    .\reset-claves.ps1 -ConnectionString 'Server=SERVIDOR\INSTANCIA;Database=duke;User ID=USUARIO_SQL;Encrypt=True;TrustServerCertificate=True;' -Aplicar
    Usa autenticacion SQL y solicita su contraseña, sin guardarla en el archivo.
    Despues solicita la clave temporal que se asignara a los usuarios del ERP.

.NOTES
    - Origen: duke.dbo.nomdbfempleados (CodEmp y nomusu).
      Para nomusu vacio o NULL, crea el nombre CW + CodEmp (por ejemplo, CW2).
      Destino: duke.dbo.nomdbfautenticacion. No copia claves antiguas ni modifica permisos.
    - Requiere las tablas ya creadas; puede cargar una tabla de autenticacion vacia.
    - -Servidor permite elegir la instancia de produccion; por defecto usa L.
    - Sin parametros requiere secrets.json junto al script. Copiar ambos al servidor.
      secrets.json contiene credenciales privadas y esta excluido de Git.
    - -ConnectionString acepta la cadena completa. Si contiene usuario SQL,
      desactiva Integrated Security y usa la contraseña indicada o la solicita.
      Tambien admite una cadena completa pasada a -Servidor por compatibilidad.
    - Para instancias (localdb)\ se usa Encrypt=False, incluso si la cadena
      indica Encrypt=True, por compatibilidad con System.Data.SqlClient.
      Para otras instancias se conserva el valor configurado (True por defecto).
    - Requiere lectura de empleados, SELECT/INSERT/UPDATE en autenticacion,
      CREATE TABLE y ALTER en dbo para crear el respaldo.
    - Corre en Windows PowerShell 5.1 (System.Data.SqlClient viene incluido).
#>

param(
    [ValidateNotNullOrEmpty()][string]$Servidor = 'L',
    [Alias('CadenaConexion')][ValidateNotNullOrEmpty()][string]$ConnectionString,
    [switch]$Aplicar,
    # appsettings.json de la API publicada en IIS; se compara su servidor/base con el destino del reset.
    [ValidateNotNullOrEmpty()][string]$ApiAppSettings = 'C:\inetpub\wwwroot\apiduke\appsettings.json',
    # Permite continuar aunque la API use otra instancia (no recomendado).
    [switch]$OmitirValidacionApi
)

# ============================================================================
# MODO DE EJECUCION - USA -Servidor O -ConnectionString, Y -Aplicar
# ============================================================================

# Con parametros explicitos se simula salvo que se indique -Aplicar.
# Sin parametros se usa el modo de secrets.json.
$WhatIf = -not $Aplicar

# ============================================================================
# NO EDITES DE AQUI EN ADELANTE
# ============================================================================

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $PSBoundParameters.ContainsKey('ConnectionString') -and -not $PSBoundParameters.ContainsKey('Servidor')) {
    $configPath = Join-Path $PSScriptRoot 'secrets.json'
    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        throw 'Falta secrets.json junto a reset-claves.ps1. Copiar ambos archivos preparados de sql\usuarios al servidor.'
    }
    $localConfig = Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $connectionProperty = $localConfig.PSObject.Properties['ConnectionString']
    $applyProperty = $localConfig.PSObject.Properties['AplicarPorDefecto']
    if ($null -eq $connectionProperty -or [string]::IsNullOrWhiteSpace($connectionProperty.Value)) {
        throw 'secrets.json debe contener una ConnectionString valida.'
    }
    if ($null -eq $applyProperty -or $applyProperty.Value -isnot [bool]) {
        throw 'secrets.json debe contener AplicarPorDefecto como true o false.'
    }
    $ConnectionString = $connectionProperty.Value
    if (-not $PSBoundParameters.ContainsKey('Aplicar')) {
        $WhatIf = -not $applyProperty.Value
    }
}

Add-Type -AssemblyName System.Data
$connectionSettings = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$connectionSettings['Encrypt'] = $true
$connectionSettings['TrustServerCertificate'] = $true

$cadenaEntrada = $ConnectionString
$rawSettings = $null
if ([string]::IsNullOrWhiteSpace($cadenaEntrada) -and $Servidor.Contains('=')) {
    $cadenaEntrada = $Servidor
}
if (-not [string]::IsNullOrWhiteSpace($cadenaEntrada)) {
    # Interpretar los valores con el parser de ADO.NET; admite valores entrecomillados.
    $rawSettings = New-Object System.Data.Common.DbConnectionStringBuilder
    $rawSettings.set_ConnectionString($cadenaEntrada)
    foreach ($key in $rawSettings.Keys) {
        $canonicalKey = if ($key -eq 'user') { 'User ID' } else { $key }
        $connectionSettings[$canonicalKey] = $rawSettings[$key]
    }
    if (-not [string]::IsNullOrWhiteSpace($connectionSettings['User ID'])) {
        # Un usuario SQL explicito debe prevalecer sobre Integrated Security=True.
        $connectionSettings['Integrated Security'] = $false
        if ([string]::IsNullOrEmpty($connectionSettings['Password'])) {
            $sqlClaveSegura = Read-Host "Contraseña SQL Server para $($connectionSettings['User ID'])" -AsSecureString
            $sqlClavePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sqlClaveSegura)
            try {
                $connectionSettings['Password'] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($sqlClavePointer)
            } finally {
                [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($sqlClavePointer)
                $sqlClaveSegura.Dispose()
            }
        }
    } elseif (-not $connectionSettings['Integrated Security']) {
        throw 'La cadena debe indicar User ID para autenticacion SQL o Integrated Security=True para Windows.'
    }
} else {
    $connectionSettings['Data Source'] = $Servidor
    $connectionSettings['Initial Catalog'] = 'duke'
    $connectionSettings['Integrated Security'] = $true
}
if ([string]::IsNullOrWhiteSpace($connectionSettings['Data Source'])) {
    throw 'La cadena debe indicar Server o Data Source.'
}
if ($connectionSettings['Initial Catalog'] -ne 'duke') {
    throw 'La cadena de conexion debe indicar Database=duke.'
}

# LocalDB usa una conexion local; System.Data.SqlClient puede rechazar Encrypt=True.
# Aplicar tambien a cadenas de secrets.json o pasadas por -Servidor/-ConnectionString.
if ($connectionSettings['Data Source'].Trim().StartsWith('(localdb)\', [StringComparison]::OrdinalIgnoreCase)) {
    $connectionSettings['Encrypt'] = $false
    Write-Host 'Conexion LocalDB: se usara Encrypt=False para evitar el error de cifrado no soportado.'
}

function Read-ClaveOculta([string]$Mensaje) {
    $claveSegura = Read-Host $Mensaje -AsSecureString
    $clavePointer = [IntPtr]::Zero
    try {
        $clavePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($claveSegura)
        return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($clavePointer)
    } finally {
        if ($clavePointer -ne [IntPtr]::Zero) {
            [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($clavePointer)
        }
        $claveSegura.Dispose()
    }
}

function Get-ApiConnectionString([string]$Ruta) {
    # Replica el orden de ASP.NET Core: appsettings.json y luego appsettings.Production.json.
    $cadena = $null
    $carpeta = Split-Path -Parent $Ruta
    foreach ($archivo in @($Ruta, (Join-Path $carpeta 'appsettings.Production.json'))) {
        if (-not (Test-Path -LiteralPath $archivo -PathType Leaf)) { continue }
        $json = Get-Content -LiteralPath $archivo -Raw -Encoding UTF8 | ConvertFrom-Json
        $seccion = $json.PSObject.Properties['ConnectionStrings']
        if ($null -eq $seccion -or $null -eq $seccion.Value) { continue }
        $duke = $seccion.Value.PSObject.Properties['Duke']
        if ($null -ne $duke -and -not [string]::IsNullOrWhiteSpace($duke.Value)) {
            $cadena = [string]$duke.Value
        }
    }
    return $cadena
}

function Get-DestinoSql([string]$Cadena) {
    $conexion = New-Object System.Data.SqlClient.SqlConnection($Cadena)
    try {
        $conexion.Open()
        $cmd = $conexion.CreateCommand()
        $cmd.CommandText = 'SELECT CONVERT(nvarchar(256), @@SERVERNAME), DB_NAME()'
        $reader = $cmd.ExecuteReader()
        try {
            $null = $reader.Read()
            return '{0}/{1}' -f $reader.GetString(0), $reader.GetString(1)
        } finally {
            $reader.Dispose()
        }
    } finally {
        $conexion.Dispose()
    }
}

function New-IdentityV3Hash {
    <#
        Genera un password_hash en formato estandar ASP.NET Core Identity v3
        (big-endian), compatible con PasswordHashVerifier.VerifyStandardIdentityHash:

            byte[0]      = 0x01                          (marcador)
            byte[1..4]   = PRF         (uint32 big-endian)  -> 1 = SHA256
            byte[5..8]   = iteraciones (uint32 big-endian)  -> 100000
            byte[9..12]  = saltLength  (uint32 big-endian)  -> 16
            byte[13..28] = salt        (16 bytes aleatorios, unico por usuario)
            byte[29..60] = subkey      (32 bytes) = PBKDF2(UTF8(password), salt, 100000, SHA256, 32)
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Password
    )

    $iterations = 100000
    $saltLength = 16
    $subkeyLength = 32
    $prf = 1  # SHA256, ver PasswordHashVerifier.TryGetAlgorithm

    $salt = New-Object byte[] $saltLength
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($salt)
    } finally {
        $rng.Dispose()
    }

    $derive = New-Object System.Security.Cryptography.Rfc2898DeriveBytes(
        $Password,
        $salt,
        $iterations,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256
    )
    try {
        $subkey = $derive.GetBytes($subkeyLength)
    } finally {
        $derive.Dispose()
    }

    function ConvertTo-BigEndianBytes([uint32]$value) {
        $b = [BitConverter]::GetBytes($value)
        if ([BitConverter]::IsLittleEndian) {
            [Array]::Reverse($b)
        }
        return $b
    }

    $result = New-Object System.Collections.Generic.List[byte]
    $result.Add([byte]0x01) | Out-Null
    $result.AddRange([byte[]](ConvertTo-BigEndianBytes([uint32]$prf)))
    $result.AddRange([byte[]](ConvertTo-BigEndianBytes([uint32]$iterations)))
    $result.AddRange([byte[]](ConvertTo-BigEndianBytes([uint32]$saltLength)))
    $result.AddRange([byte[]]$salt)
    $result.AddRange([byte[]]$subkey)

    return [Convert]::ToBase64String($result.ToArray())
}

function Test-IdentityV3Hash {
    # Misma verificacion que PasswordHashVerifier.VerifyStandardIdentityHash (formato big-endian).
    param(
        [Parameter(Mandatory = $true)][string]$Password,
        [Parameter(Mandatory = $true)][string]$Hash
    )

    $bytes = [Convert]::FromBase64String($Hash)
    if ($bytes.Length -lt 13 -or $bytes[0] -ne 1) { return $false }
    $leer = {
        param([int]$offset)
        $b = $bytes[$offset..($offset + 3)]
        if ([BitConverter]::IsLittleEndian) { [Array]::Reverse($b) }
        [BitConverter]::ToUInt32([byte[]]$b, 0)
    }
    $prf = & $leer 1
    $iterations = & $leer 5
    $saltLength = [int](& $leer 9)
    $algoritmo = switch ($prf) {
        0 { [System.Security.Cryptography.HashAlgorithmName]::SHA1 }
        1 { [System.Security.Cryptography.HashAlgorithmName]::SHA256 }
        2 { [System.Security.Cryptography.HashAlgorithmName]::SHA512 }
        default { return $false }
    }
    $subkeyLength = $bytes.Length - 13 - $saltLength
    if ($saltLength -eq 0 -or $subkeyLength -le 0) { return $false }
    $salt = [byte[]]$bytes[13..(12 + $saltLength)]
    $esperado = [byte[]]$bytes[(13 + $saltLength)..($bytes.Length - 1)]

    $derive = New-Object System.Security.Cryptography.Rfc2898DeriveBytes($Password, $salt, [int]$iterations, $algoritmo)
    try {
        $actual = $derive.GetBytes($subkeyLength)
    } finally {
        $derive.Dispose()
    }
    return [Convert]::ToBase64String($actual) -eq [Convert]::ToBase64String($esperado)
}

Write-Host "=============================================================="
Write-Host " Reset de claves - duke.dbo.nomdbfautenticacion"
Write-Host "=============================================================="
Write-Host "Modo: $(if ($WhatIf) { 'SIMULACION (WhatIf) - no se escribe nada' } else { 'APLICAR CAMBIOS' })"
Write-Host ""

$connection = New-Object System.Data.SqlClient.SqlConnection($connectionSettings.ConnectionString)

try {
    Write-Host "Destino configurado: servidor=$($connectionSettings['Data Source']) base=$($connection.Database)"
    $destinoReset = Get-DestinoSql $connectionSettings.ConnectionString
    Write-Host "Destino real del reset (@@SERVERNAME/base): $destinoReset"

    # La API valida contra su propia cadena "Duke"; si apunta a otra instancia
    # (p. ej. Server=. frente a SERVIDOR\INSTANCIA) el login responde InvalidCredentials.
    if (Test-Path -LiteralPath $ApiAppSettings -PathType Leaf) {
        $cadenaApi = Get-ApiConnectionString $ApiAppSettings
        if ([string]::IsNullOrWhiteSpace($cadenaApi)) {
            Write-Host "AVISO: $ApiAppSettings no tiene ConnectionStrings:Duke; no se pudo comparar con la API." -ForegroundColor Yellow
        } else {
            $destinoApi = Get-DestinoSql $cadenaApi
            Write-Host "Destino de la API      (@@SERVERNAME/base): $destinoApi"
            if ($destinoApi -ne $destinoReset) {
                $mensaje = "La API ($ApiAppSettings) usa $destinoApi, pero el reset escribiria en $destinoReset. " +
                    'El login seguiria fallando con InvalidCredentials. Corrige secrets.json/-ConnectionString ' +
                    'o el "Duke" de la API para que apunten a la misma instancia.'
                if (-not $OmitirValidacionApi) { throw $mensaje }
                Write-Host "AVISO: $mensaje" -ForegroundColor Yellow
            }
        }
    } else {
        Write-Host "AVISO: no se encontro $ApiAppSettings. Usa -ApiAppSettings para validar que la API lee la misma base." -ForegroundColor Yellow
    }
    Write-Host ""

    $connection.Open()
    $destinationCmd = $connection.CreateCommand()
    $destinationCmd.CommandText = @"
IF DB_NAME() <> N'duke'
    THROW 50000, N'El reset solo esta preparado para la base duke.', 1;
IF OBJECT_ID(N'dbo.nomdbfautenticacion', N'U') IS NULL
    THROW 50001, N'Crear primero dbo.nomdbfautenticacion con el script SQL de preparacion.', 1;
IF OBJECT_ID(N'dbo.nomdbfempleados', N'U') IS NULL
    THROW 50002, N'Falta dbo.nomdbfempleados, que es el origen de los usuarios.', 1;
IF EXISTS (
    SELECT 1 FROM (VALUES
        (N'nomdbfempleados', N'CodEmp'), (N'nomdbfempleados', N'nomusu'),
        (N'nomdbfautenticacion', N'codemp'), (N'nomdbfautenticacion', N'nomusu_normalizado'),
        (N'nomdbfautenticacion', N'password_hash'), (N'nomdbfautenticacion', N'intentos_fallidos'),
        (N'nomdbfautenticacion', N'esta_bloqueado'), (N'nomdbfautenticacion', N'debe_cambiar_clave'),
        (N'nomdbfautenticacion', N'version_seguridad'), (N'nomdbfautenticacion', N'clave_cambiada_utc'),
        (N'nomdbfautenticacion', N'bloqueado_utc'), (N'nomdbfautenticacion', N'actualizado_por'),
        (N'nomdbfautenticacion', N'actualizado_utc')
    ) requerido(tabla, columna)
    WHERE COL_LENGTH(N'dbo.' + requerido.tabla, requerido.columna) IS NULL
)
    THROW 50003, N'Faltan columnas requeridas en las tablas de empleados o autenticacion.', 1;
"@
    $destinationCmd.ExecuteNonQuery() | Out-Null

    # Incluir cuentas actuales y empleados que aun no tienen credenciales.
    # Para empleados sin nomusu, generar CW + CodEmp. Conservar cuentas existentes.
    $planSql = @"
SELECT a.codemp, a.nomusu_normalizado COLLATE DATABASE_DEFAULT AS nomusu_normalizado,
    CAST(0 AS bit) AS es_nuevo
FROM dbo.nomdbfautenticacion a
UNION ALL
SELECT e.CodEmp,
    COALESCE(LOWER(NULLIF(LTRIM(RTRIM(e.nomusu)), N'')),
        N'CW' + CONVERT(nvarchar(11), e.CodEmp)) COLLATE DATABASE_DEFAULT,
    CAST(1 AS bit)
FROM dbo.nomdbfempleados e
WHERE NOT EXISTS (SELECT 1 FROM dbo.nomdbfautenticacion a WHERE a.codemp = e.CodEmp)
"@

    $validationCmd = $connection.CreateCommand()
    $validationCmd.CommandText = @"
IF EXISTS (SELECT codemp FROM ($planSql) usuarios GROUP BY codemp HAVING COUNT(*) > 1)
    THROW 50004, N'Hay codigos de empleado duplicados. No se aplicaron cambios.', 1;
IF EXISTS (
    SELECT LOWER(LTRIM(RTRIM(nomusu_normalizado)))
    FROM ($planSql) usuarios
    GROUP BY LOWER(LTRIM(RTRIM(nomusu_normalizado))) HAVING COUNT(*) > 1
)
    THROW 50005, N'Hay nombres de usuario duplicados entre empleados y cuentas existentes. No se aplicaron cambios.', 1;
IF EXISTS (
    SELECT 1 FROM ($planSql) usuarios
    WHERE DATALENGTH(nomusu_normalizado) > COL_LENGTH(N'dbo.nomdbfautenticacion', N'nomusu_normalizado')
        OR NULLIF(LTRIM(RTRIM(nomusu_normalizado)), N'') IS NULL
)
    THROW 50006, N'Hay nombres de usuario vacios o que exceden la longitud permitida.', 1;
"@
    $validationCmd.ExecuteNonQuery() | Out-Null

    $readCmd = $connection.CreateCommand()
    $readCmd.CommandText = "SELECT codemp, nomusu_normalizado, es_nuevo FROM ($planSql) usuarios ORDER BY codemp"
    $reader = $readCmd.ExecuteReader()
    $usuarios = New-Object System.Collections.Generic.List[object]
    try {
        while ($reader.Read()) {
            $usuarios.Add([pscustomobject]@{
                CodEmp = $reader.GetInt32(0)
                Usuario = $reader.GetString(1)
                Nuevo = $reader.GetBoolean(2)
            }) | Out-Null
        }
    } finally {
        $reader.Dispose()
    }
    $nuevos = @($usuarios | Where-Object { $_.Nuevo }).Count
    Write-Host "Cuentas existentes: $($usuarios.Count - $nuevos)"
    Write-Host "Usuarios de empleados pendientes de crear: $nuevos"
    Write-Host "Total de usuarios para reset: $($usuarios.Count)"
    if ($usuarios.Count -eq 0) {
        throw 'No hay cuentas ni empleados en este destino. Revisar el servidor, la base y dbo.nomdbfempleados.'
    }
    Write-Host ""

    # Se pide dos veces porque la entrada esta oculta: un error de tecleo
    # dejaria a todos los usuarios con una clave que nadie conoce.
    Write-Host 'Escribe la clave completa y pulsa Enter. Los asteriscos ocultan los caracteres ingresados.'
    do {
        $ClaveTemporal = Read-ClaveOculta 'Clave temporal para todos los usuarios (4 a 128 caracteres)'
        $claveValida = -not [string]::IsNullOrWhiteSpace($ClaveTemporal) -and
            $ClaveTemporal.Length -ge 4 -and $ClaveTemporal.Length -le 128
        if (-not $claveValida) {
            Write-Host "Clave no valida: se recibieron $($ClaveTemporal.Length) caracteres. Debe tener entre 4 y 128 y no contener solo espacios. Intenta de nuevo (Ctrl+C para cancelar)." -ForegroundColor Yellow
            $ClaveTemporal = $null
            continue
        }
        $confirmacion = Read-ClaveOculta 'Repite la clave temporal'
        if ($confirmacion -cne $ClaveTemporal) {
            Write-Host 'Las claves no coinciden. Intenta de nuevo (Ctrl+C para cancelar).' -ForegroundColor Yellow
            $claveValida = $false
            $ClaveTemporal = $null
        }
        $confirmacion = $null
    } until ($claveValida)
    Write-Host "Clave aceptada ($($ClaveTemporal.Length) caracteres; distingue mayusculas y minusculas)."
    Write-Host ""

    $backupName = "nomdbfautenticacion_backup_{0:yyyyMMddHHmmssfff}" -f (Get-Date)

    if (-not $WhatIf) {
        $checkBackupCmd = $connection.CreateCommand()
        $checkBackupCmd.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE name = @name"
        $checkBackupCmd.Parameters.AddWithValue('@name', $backupName) | Out-Null
        $exists = [int]$checkBackupCmd.ExecuteScalar()
        if ($exists -gt 0) {
            throw "La tabla de respaldo '$backupName' ya existe. Aborta para no sobrescribir un respaldo previo."
        }

        Write-Host "Creando respaldo dbo.$backupName ..."
        $backupCmd = $connection.CreateCommand()
        $backupCmd.CommandText = "SELECT * INTO dbo.$backupName FROM dbo.nomdbfautenticacion"
        $backupCmd.ExecuteNonQuery() | Out-Null
        Write-Host "Respaldo creado."
        Write-Host ""
    } else {
        Write-Host "[WhatIf] Se crearia el respaldo dbo.$backupName (omitido en simulacion)."
        Write-Host ""
    }

    $transaction = $null
    if (-not $WhatIf) {
        $transaction = $connection.BeginTransaction()
    }

    $updated = 0
    $created = 0
    try {
        foreach ($usuario in $usuarios) {
            $hash = New-IdentityV3Hash -Password $ClaveTemporal

            if ($WhatIf) {
                $accion = if ($usuario.Nuevo) { 'crear cuenta y asignar clave' } else { 'resetear clave' }
                Write-Host "[WhatIf] codemp=$($usuario.CodEmp) usuario=$($usuario.Usuario) -> $accion (no se escribe)"
                continue
            }

            $updateCmd = $connection.CreateCommand()
            $updateCmd.Transaction = $transaction
            if ($usuario.Nuevo) {
                $updateCmd.CommandText = @"
INSERT INTO dbo.nomdbfautenticacion (
    codemp, nomusu_normalizado, password_hash, debe_cambiar_clave, esta_bloqueado,
    intentos_fallidos, bloqueado_utc, version_seguridad, clave_cambiada_utc,
    actualizado_por, actualizado_utc
)
VALUES (@codemp, @usuario, @hash, 1, 0, 0, NULL, NEWID(), SYSUTCDATETIME(), NULL, SYSUTCDATETIME());
"@
                $updateCmd.Parameters.AddWithValue('@usuario', $usuario.Usuario) | Out-Null
            } else {
                $updateCmd.CommandText = @"
UPDATE dbo.nomdbfautenticacion SET
    password_hash      = @hash,
    debe_cambiar_clave = 1,
    esta_bloqueado      = 0,
    intentos_fallidos   = 0,
    bloqueado_utc       = NULL,
    version_seguridad   = NEWID(),
    clave_cambiada_utc  = SYSUTCDATETIME(),
    actualizado_utc     = SYSUTCDATETIME()
WHERE codemp = @codemp;
"@
            }
            $updateCmd.Parameters.AddWithValue('@hash', $hash) | Out-Null
            $updateCmd.Parameters.AddWithValue('@codemp', $usuario.CodEmp) | Out-Null
            $rows = $updateCmd.ExecuteNonQuery()
            if ($rows -ne 1) {
                throw "Se esperaba exactamente una cuenta para codemp=$($usuario.CodEmp); se afectaron $rows filas. Se revertira la carga y el reset."
            }
            if ($usuario.Nuevo) { $created += $rows }
            $updated += $rows
            Write-Host "codemp=$($usuario.CodEmp) usuario=$($usuario.Usuario) -> actualizado"
        }

        if (-not $WhatIf) {
            # Releer lo escrito con la misma consulta de login de la API antes de confirmar.
            $verifyCmd = $connection.CreateCommand()
            $verifyCmd.Transaction = $transaction
            $verifyCmd.CommandText = @"
SELECT a.codemp, RTRIM(a.nomusu_normalizado), a.password_hash, a.esta_bloqueado,
    CAST(CASE WHEN e.nulo <> 0 THEN 1 ELSE 0 END AS bit)
FROM dbo.nomdbfautenticacion a
LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = a.codemp
ORDER BY a.codemp
"@
            $verifyReader = $verifyCmd.ExecuteReader()
            $fallidos = New-Object System.Collections.Generic.List[string]
            $sinAcceso = New-Object System.Collections.Generic.List[string]
            try {
                while ($verifyReader.Read()) {
                    $etiqueta = "codemp=$($verifyReader.GetInt32(0)) usuario=$($verifyReader.GetString(1))"
                    if ($verifyReader.IsDBNull(2) -or -not (Test-IdentityV3Hash -Password $ClaveTemporal -Hash $verifyReader.GetString(2))) {
                        $fallidos.Add($etiqueta) | Out-Null
                    } elseif ($verifyReader.GetBoolean(3) -or $verifyReader.GetBoolean(4)) {
                        $sinAcceso.Add("$etiqueta (bloqueado o empleado anulado)") | Out-Null
                    }
                }
            } finally {
                $verifyReader.Dispose()
            }
            if ($fallidos.Count -gt 0) {
                throw "La clave no verifica para: $($fallidos -join ', '). Se revertiran los cambios."
            }
            $transaction.Commit()
            Write-Host ""
            Write-Host "Verificacion: la clave temporal valida contra el hash de todas las cuentas."
            foreach ($item in $sinAcceso) {
                Write-Host "AVISO: no podra iniciar sesion: $item" -ForegroundColor Yellow
            }
        }
    } catch {
        if ($transaction) {
            $transaction.Rollback()
        }
        throw
    } finally {
        if ($transaction) { $transaction.Dispose() }
    }

    Write-Host ""
    Write-Host "=============================================================="
    if ($WhatIf) {
        Write-Host "SIMULACION completa. Cuentas que se crearian: $nuevos. Total de claves: $($usuarios.Count)"
        Write-Host "Ningun cambio fue escrito. Ejecuta con -Aplicar para cargar usuarios y resetear claves."
    } else {
        Write-Host "Cuentas creadas desde empleados: $created"
        Write-Host "Cuentas existentes actualizadas: $($updated - $created)"
        Write-Host "Total de claves asignadas: $updated"
        Write-Host "Respaldo previo:    dbo.$backupName"
        Write-Host "Base actualizada:   $destinoReset"
        Write-Host "Usuarios para iniciar sesion (no distingue mayusculas): $(($usuarios | ForEach-Object { $_.Usuario }) -join ', ')"
        Write-Host "Clave temporal aplicada a todos los usuarios reseteados."
        Write-Host "Recuerda comunicar la clave por un canal seguro y pedir que la cambien."
    }
    Write-Host "=============================================================="
} finally {
    $connection.Dispose()
    $connectionSettings.Clear()
    $cadenaEntrada = $null
    if ($rawSettings) { $rawSettings.Clear() }
    $ClaveTemporal = $null
}
