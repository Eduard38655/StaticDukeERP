/*
  Destino verificado: instancia local L, base duke.
  Cuenta del pool: IIS APPPOOL\apiduke.
  Ejecutar solamente con autorización explícita para crear el login/usuario
  y conceder los permisos de autenticación descritos a continuación.

  Ejecutar en SSMS con una cuenta sysadmin, antes de reset-claves.ps1.
  Crea las tablas de autenticación que falten con el esquema verificado en L.
  Si la tabla de credenciales es nueva, carga los empleados con nomusu informado,
  sin contraseña; reset-claves.ps1 generará los hashes posteriormente.
  Conserva las tablas, credenciales y permisos de negocio existentes.
  nomdbfempleados y nomdbfpermisos deben proceder de la base ERP existente.
  No se crean tablas de negocio vacías ni se asignan permisos funcionales.

  Alcance: tablas de autenticación, login, sesión/permisos, cierre y cambio de clave.
  Los permisos de los demás módulos del ERP se deben revisar por separado.
  El pool apiduke debe existir en IIS para resolver su cuenta Windows.
  Ejecutar el PS1 con la misma cuenta administradora y en Server=L;Database=duke.
  El respaldo SELECT INTO del PS1 requiere CREATE TABLE y ALTER en el esquema dbo;
  esos permisos de mantenimiento NO se conceden a la cuenta del API.
*/
USE [duke];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) <> N'L'
    THROW 50000, N'Este script solo está preparado para la instancia local L.', 1;

IF IS_SRVROLEMEMBER(N'sysadmin') <> 1
    THROW 50004, N'Ejecutar con una cuenta sysadmin para verificar objetos y configurar el login IIS.', 1;

IF OBJECT_ID(N'dbo.nomdbfempleados', N'U') IS NULL
    THROW 50001, N'Falta dbo.nomdbfempleados en duke. Restaurar la tabla de empleados del ERP antes de continuar.', 1;

IF OBJECT_ID(N'dbo.nomdbfpermisos', N'U') IS NULL
    THROW 50001, N'Falta dbo.nomdbfpermisos en duke. Restaurar los permisos de negocio del ERP antes de continuar.', 1;

IF (OBJECT_ID(N'dbo.nomdbfautenticacion') IS NOT NULL
        AND OBJECT_ID(N'dbo.nomdbfautenticacion', N'U') IS NULL)
    OR (OBJECT_ID(N'dbo.nomdbfautenticacion_auditoria') IS NOT NULL
        AND OBJECT_ID(N'dbo.nomdbfautenticacion_auditoria', N'U') IS NULL)
    THROW 50005, N'Existe un objeto de autenticación que no es una tabla. Revisar su definición.', 1;

IF EXISTS (
    SELECT 1 FROM sys.server_principals
    WHERE name = N'IIS APPPOOL\apiduke' AND type <> 'U'
)
    THROW 50002, N'Existe un principal con ese nombre que no es un login Windows.', 1;

IF EXISTS (
    SELECT 1 FROM sys.database_principals
    WHERE name = N'IIS APPPOOL\apiduke'
      AND (type <> 'U' OR SUSER_SID(N'IIS APPPOOL\apiduke') IS NULL
           OR sid <> SUSER_SID(N'IIS APPPOOL\apiduke'))
)
    THROW 50003, N'Existe un usuario incompatible. Revisar su mapeo antes de aplicar permisos.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @CredencialesNuevas bit = 0;

    IF OBJECT_ID(N'dbo.nomdbfautenticacion', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.nomdbfautenticacion (
            codemp int NOT NULL CONSTRAINT PK_nomdbfautenticacion PRIMARY KEY,
            nomusu_normalizado nvarchar(15) NOT NULL,
            password_hash varchar(512) NULL,
            intentos_fallidos tinyint NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_intentos DEFAULT (0),
            esta_bloqueado bit NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_bloqueado DEFAULT (0),
            debe_cambiar_clave bit NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_cambiar DEFAULT (1),
            version_seguridad uniqueidentifier NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_version DEFAULT (NEWID()),
            clave_cambiada_utc datetime2(0) NULL,
            bloqueado_utc datetime2(0) NULL,
            actualizado_por int NULL,
            actualizado_utc datetime2(0) NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_actualizado DEFAULT (SYSUTCDATETIME()),
            row_version rowversion NOT NULL,
            CONSTRAINT CK_nomdbfautenticacion_intentos CHECK (intentos_fallidos BETWEEN 0 AND 3)
        );
        CREATE UNIQUE INDEX UX_nomdbfautenticacion_nomusu
            ON dbo.nomdbfautenticacion (nomusu_normalizado);
        SET @CredencialesNuevas = 1;
    END;

    IF OBJECT_ID(N'dbo.nomdbfautenticacion_auditoria', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.nomdbfautenticacion_auditoria (
            id bigint IDENTITY(1, 1) NOT NULL
                CONSTRAINT PK_nomdbfautenticacion_auditoria PRIMARY KEY,
            codemp int NULL,
            actor_codemp int NULL,
            evento varchar(50) NOT NULL,
            direccion_ip varchar(45) NULL,
            fecha_utc datetime2(0) NOT NULL
                CONSTRAINT DF_nomdbfautenticacion_auditoria_fecha DEFAULT (SYSUTCDATETIME())
        );
        CREATE INDEX IX_nomdbfautenticacion_auditoria_codemp_fecha
            ON dbo.nomdbfautenticacion_auditoria (codemp, fecha_utc);
    END;

    -- Comprobar también tablas preexistentes antes de cargar usuarios o conceder permisos.
    DECLARE @ColumnaFaltante nvarchar(300);
    SELECT TOP (1) @ColumnaFaltante = N'dbo.' + requerido.tabla + N'.' + requerido.columna
    FROM (VALUES
        (N'nomdbfempleados', N'CodEmp'), (N'nomdbfempleados', N'nomemp'),
        (N'nomdbfempleados', N'nulo'), (N'nomdbfempleados', N'nomusu'),
        (N'nomdbfpermisos', N'numreg'), (N'nomdbfpermisos', N'codusu'),
        (N'nomdbfpermisos', N'desreg'), (N'nomdbfpermisos', N'perusu'),
        (N'nomdbfpermisos', N'percre'), (N'nomdbfpermisos', N'permod'),
        (N'nomdbfpermisos', N'percan'), (N'nomdbfpermisos', N'perimp'),
        (N'nomdbfautenticacion', N'codemp'), (N'nomdbfautenticacion', N'nomusu_normalizado'),
        (N'nomdbfautenticacion', N'password_hash'), (N'nomdbfautenticacion', N'intentos_fallidos'),
        (N'nomdbfautenticacion', N'esta_bloqueado'), (N'nomdbfautenticacion', N'debe_cambiar_clave'),
        (N'nomdbfautenticacion', N'version_seguridad'), (N'nomdbfautenticacion', N'clave_cambiada_utc'),
        (N'nomdbfautenticacion', N'bloqueado_utc'), (N'nomdbfautenticacion', N'actualizado_por'),
        (N'nomdbfautenticacion', N'actualizado_utc'), (N'nomdbfautenticacion', N'row_version'),
        (N'nomdbfautenticacion_auditoria', N'id'), (N'nomdbfautenticacion_auditoria', N'codemp'),
        (N'nomdbfautenticacion_auditoria', N'actor_codemp'), (N'nomdbfautenticacion_auditoria', N'evento'),
        (N'nomdbfautenticacion_auditoria', N'direccion_ip'), (N'nomdbfautenticacion_auditoria', N'fecha_utc')
    ) requerido(tabla, columna)
    WHERE COL_LENGTH(N'dbo.' + requerido.tabla, requerido.columna) IS NULL
    ORDER BY requerido.tabla, requerido.columna;

    IF @ColumnaFaltante IS NOT NULL
    BEGIN
        DECLARE @Mensaje nvarchar(2048) = N'Falta la columna ' + @ColumnaFaltante
            + N'. Revisar el esquema existente. No se aplicaron cambios.';
        THROW 50006, @Mensaje, 1;
    END;

    IF @CredencialesNuevas = 1
    BEGIN
        -- Compilar después del CREATE TABLE para admitir una base sin autenticación.
        EXEC sys.sp_executesql N'
            IF EXISTS (
                SELECT LOWER(LTRIM(RTRIM(nomusu)))
                FROM dbo.nomdbfempleados
                WHERE NULLIF(LTRIM(RTRIM(nomusu)), N'''') IS NOT NULL
                GROUP BY LOWER(LTRIM(RTRIM(nomusu))) HAVING COUNT(*) > 1
            )
                THROW 50007, N''Hay nombres de usuario duplicados en nomdbfempleados. Corregirlos antes de crear las credenciales.'', 1;
            IF EXISTS (
                SELECT CodEmp FROM dbo.nomdbfempleados
                WHERE NULLIF(LTRIM(RTRIM(nomusu)), N'''') IS NOT NULL
                GROUP BY CodEmp HAVING COUNT(*) > 1
            )
                THROW 50008, N''Hay códigos de empleado duplicados con nombre de usuario.'', 1;
            INSERT INTO dbo.nomdbfautenticacion (codemp, nomusu_normalizado)
            SELECT CodEmp, LOWER(LTRIM(RTRIM(nomusu)))
            FROM dbo.nomdbfempleados
            WHERE NULLIF(LTRIM(RTRIM(nomusu)), N'''') IS NOT NULL;
        ';
    END;

    IF SUSER_ID(N'IIS APPPOOL\apiduke') IS NULL
        CREATE LOGIN [IIS APPPOOL\apiduke] FROM WINDOWS WITH DEFAULT_DATABASE = [duke];

    IF DATABASE_PRINCIPAL_ID(N'IIS APPPOOL\apiduke') IS NULL
        CREATE USER [IIS APPPOOL\apiduke] FOR LOGIN [IIS APPPOOL\apiduke]
            WITH DEFAULT_SCHEMA = [dbo];

    -- Compilar los GRANT después de crear y validar las tablas.
    EXEC sys.sp_executesql N'
    GRANT CONNECT TO [IIS APPPOOL\apiduke];
    GRANT SELECT ON OBJECT::dbo.nomdbfautenticacion TO [IIS APPPOOL\apiduke];
    GRANT SELECT ON OBJECT::dbo.nomdbfempleados (CodEmp, nomemp, nulo)
        TO [IIS APPPOOL\apiduke];
    GRANT SELECT ON OBJECT::dbo.nomdbfpermisos
        (numreg, codusu, desreg, perusu, percre, permod, percan, perimp)
        TO [IIS APPPOOL\apiduke];
    GRANT INSERT ON OBJECT::dbo.nomdbfautenticacion_auditoria TO [IIS APPPOOL\apiduke];
    GRANT UPDATE ON OBJECT::dbo.nomdbfautenticacion
        (password_hash, debe_cambiar_clave, version_seguridad, clave_cambiada_utc,
         actualizado_por, actualizado_utc, intentos_fallidos)
        TO [IIS APPPOOL\apiduke];
    ';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;

EXEC sys.sp_executesql N'
    SELECT @@SERVERNAME AS servidor, DB_NAME() AS base_datos,
        N''Tablas y permisos de autenticación preparados. Ejecutar después reset-claves.ps1 en este destino.'' AS resultado,
        COUNT(*) AS usuarios_para_reset
    FROM dbo.nomdbfautenticacion;
';
