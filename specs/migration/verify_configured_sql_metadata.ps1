$SettingsPath = 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json'

# Read-only metadata probe. Never prints or exports a connection string or business rows.
Add-Type -AssemblyName System.Data
try {
  $sqlMetadataRepoPath = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
  $settings = Get-Content -LiteralPath (Join-Path $sqlMetadataRepoPath $SettingsPath) -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
  $sqlMetadataConnectionValue = $settings.ConnectionStrings.Duke
  $sqlMetadataSources = @('appsettings.Development.json')
  [xml]$sqlMetadataProject = Get-Content -LiteralPath (Join-Path $sqlMetadataRepoPath 'src/Presentation/Api/DukeERP.Api/DukeERP.Api.csproj') -Raw -Encoding UTF8 -ErrorAction Stop
  $sqlMetadataSecretsId = @($sqlMetadataProject.Project.PropertyGroup.UserSecretsId | Where-Object { $_ })
  if ($sqlMetadataSecretsId.Count -ne 1 -or $sqlMetadataSecretsId[0] -notmatch '^[a-zA-Z0-9._-]+$') { throw 'Invalid Development secrets identifier.' }
  $sqlMetadataSecretsPath = Join-Path ([Environment]::GetFolderPath('ApplicationData')) ('Microsoft/UserSecrets/' + $sqlMetadataSecretsId[0] + '/secrets.json')
  if (Test-Path -LiteralPath $sqlMetadataSecretsPath) {
    $sqlMetadataSecrets = Get-Content -LiteralPath $sqlMetadataSecretsPath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    $sqlMetadataFlatSecret = $sqlMetadataSecrets.PSObject.Properties['ConnectionStrings:Duke']
    $sqlMetadataNestedSecret = if ($sqlMetadataSecrets.ConnectionStrings) { $sqlMetadataSecrets.ConnectionStrings.PSObject.Properties['Duke'] } else { $null }
    if ($null -ne $sqlMetadataFlatSecret -and $null -ne $sqlMetadataNestedSecret) { throw 'Ambiguous Development connection.' }
    if ($null -ne $sqlMetadataFlatSecret) {
      $sqlMetadataConnectionValue = $sqlMetadataSecrets.'ConnectionStrings:Duke'
      $sqlMetadataSources += 'Development User Secrets'
    }
    elseif ($null -ne $sqlMetadataNestedSecret) {
      $sqlMetadataConnectionValue = $sqlMetadataSecrets.ConnectionStrings.Duke
      $sqlMetadataSources += 'Development User Secrets'
    }
  }
  if ([string]::IsNullOrWhiteSpace($sqlMetadataConnectionValue)) { throw 'Missing Development connection.' }
  $sqlMetadataBuilder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder($sqlMetadataConnectionValue)
}
catch {
  # Parser errors can contain source text. Suppress them and never fall back to another environment.
  throw 'Unable to resolve the authorized Development configuration; no SQL connection opened.'
}
$sqlMetadataBuilder['Connect Timeout'] = 5
$sqlMetadataResult = [ordered]@{
  checkedUtc = [DateTime]::UtcNow.ToString('o')
  source = 'Authorized effective Development Duke connection, catalog SELECTs only; no business procedures or application authentication'
  configurationSources = $sqlMetadataSources
  settingsPath = $SettingsPath
  server = $sqlMetadataBuilder.DataSource
  database = $sqlMetadataBuilder.InitialCatalog
  available = $false
  columns = @()
  modules = @()
  parameters = @()
  dependencies = @()
  foreignKeys = @()
  triggers = @()
  indexes = @()
}
$sqlMetadataConnection = New-Object System.Data.SqlClient.SqlConnection($sqlMetadataBuilder.ConnectionString)
try {
  $sqlMetadataConnection.Open()
  $sqlMetadataCommand = $sqlMetadataConnection.CreateCommand()
  $sqlMetadataCommand.CommandTimeout = 15
  $sqlMetadataCommand.CommandText = "SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name, DB_NAME() AS database_name;"
  $sqlMetadataReader = $sqlMetadataCommand.ExecuteReader()
  if ($sqlMetadataReader.Read()) {
    $sqlMetadataResult.connectedServer = $sqlMetadataReader.GetString(0)
    $sqlMetadataResult.connectedDatabase = $sqlMetadataReader.GetString(1)
  }
  $sqlMetadataReader.Close()
  $sqlMetadataCommand.CommandText = @'
SELECT DB_NAME() COLLATE DATABASE_DEFAULT AS database_name,
       s.name COLLATE DATABASE_DEFAULT AS schema_name, t.name COLLATE DATABASE_DEFAULT AS table_name,
       c.name COLLATE DATABASE_DEFAULT AS column_name, ty.name COLLATE DATABASE_DEFAULT AS type_name,
       c.precision, c.scale, c.is_nullable
FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE t.name IN ('invdbfordenes','invdbfdetordenes','invdbfcompras','invdbfdetcompras',
 'invdbfdevcompras','invdbfdetdevcompras','invdbfcuadrecaja','invdbfcuadrecaja_detalle')
UNION ALL
SELECT 'duke_comun', s.name COLLATE DATABASE_DEFAULT, t.name COLLATE DATABASE_DEFAULT,
       c.name COLLATE DATABASE_DEFAULT, ty.name COLLATE DATABASE_DEFAULT, c.precision, c.scale, c.is_nullable
FROM duke_comun.sys.tables t JOIN duke_comun.sys.schemas s ON s.schema_id = t.schema_id
JOIN duke_comun.sys.columns c ON c.object_id = t.object_id
JOIN duke_comun.sys.types ty ON ty.user_type_id = c.user_type_id
WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial','InvdbfProductos','invdbfunidades')
ORDER BY database_name, table_name, column_name;
'@
  $sqlMetadataReader = $sqlMetadataCommand.ExecuteReader()
  $sqlMetadataRows = @()
  while ($sqlMetadataReader.Read()) {
    $sqlMetadataRow = [ordered]@{}
    for ($sqlMetadataIndex = 0; $sqlMetadataIndex -lt $sqlMetadataReader.FieldCount; $sqlMetadataIndex++) {
      $sqlMetadataRow[$sqlMetadataReader.GetName($sqlMetadataIndex)] = $sqlMetadataReader.GetValue($sqlMetadataIndex)
    }
    $sqlMetadataRows += [PSCustomObject]$sqlMetadataRow
  }
  $sqlMetadataReader.Close()
  # Inspect module definitions and contracts, never execute the modules.
  $sqlMetadataCommand.CommandText = @'
SELECT s.name AS schema_name, o.name, o.type_desc,
       OBJECTPROPERTY(o.object_id, 'IsEncrypted') AS encrypted, m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id = o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id = o.object_id
WHERE o.name IN ('pa_Inv_compras','pa_Inv_compras_cancelacion',
 'pa_Inv_devoluciones_compras','pa_Inv_devoluciones_compras_cancelacion',
 'pa_inv_ordenes_compras','pa_inv_ordenes_compras_cancelacion',
 'pa_Inv_inventario_inicial','pa_inv_cuadre_caja','pa_inv_cuadre_caja_cancelacion',
 'view_inv_ordenes','view_inv_detalle_ordenes','view_inv_compras','view_inv_detalle_compras',
 'view_inv_dev_Compras','view_inv_detalle_dev_compras')
ORDER BY o.name;
SELECT OBJECT_NAME(p.object_id) AS object_name, p.parameter_id, p.name,
       TYPE_NAME(p.user_type_id) AS type_name, p.max_length, p.precision, p.scale, p.is_output
FROM sys.parameters p WHERE OBJECT_NAME(p.object_id) IN
 ('pa_Inv_compras','pa_Inv_compras_cancelacion','pa_Inv_devoluciones_compras',
 'pa_Inv_devoluciones_compras_cancelacion','pa_inv_ordenes_compras',
 'pa_inv_ordenes_compras_cancelacion','pa_Inv_inventario_inicial',
 'pa_inv_cuadre_caja','pa_inv_cuadre_caja_cancelacion')
ORDER BY object_name, p.parameter_id;
SELECT OBJECT_NAME(referencing_id) AS source, referenced_database_name,
       referenced_schema_name, referenced_entity_name
FROM sys.sql_expression_dependencies WHERE OBJECT_NAME(referencing_id) IN
 ('pa_Inv_compras','pa_Inv_compras_cancelacion','pa_Inv_devoluciones_compras',
 'pa_Inv_devoluciones_compras_cancelacion','pa_inv_ordenes_compras',
 'pa_inv_ordenes_compras_cancelacion','pa_Inv_inventario_inicial',
 'pa_inv_cuadre_caja','pa_inv_cuadre_caja_cancelacion',
 'view_inv_ordenes','view_inv_detalle_ordenes','view_inv_compras','view_inv_detalle_compras',
 'view_inv_dev_Compras','view_inv_detalle_dev_compras')
ORDER BY source, referenced_entity_name;
SELECT fk.name, OBJECT_SCHEMA_NAME(fk.parent_object_id) AS schema_name,
       OBJECT_NAME(fk.parent_object_id) AS source_table, pc.name AS source_column,
       OBJECT_NAME(fk.referenced_object_id) AS target_table, rc.name AS target_column
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
JOIN sys.columns pc ON pc.object_id=fc.parent_object_id AND pc.column_id=fc.parent_column_id
JOIN sys.columns rc ON rc.object_id=fc.referenced_object_id AND rc.column_id=fc.referenced_column_id
WHERE OBJECT_NAME(fk.parent_object_id) IN ('invdbfordenes','invdbfdetordenes')
   OR OBJECT_NAME(fk.referenced_object_id) IN ('invdbfordenes','invdbfdetordenes');
SELECT tr.name, tr.is_disabled, tr.is_instead_of_trigger, m.definition
FROM sys.triggers tr LEFT JOIN sys.sql_modules m ON m.object_id=tr.object_id
WHERE OBJECT_NAME(tr.parent_id) IN ('invdbfordenes','invdbfdetordenes');
SELECT t.name AS table_name, i.name AS index_name, i.is_unique, i.is_primary_key,
       i.is_disabled, i.has_filter, i.filter_definition, ic.key_ordinal, ic.is_included_column,
       c.name AS column_name
FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.name IN ('invdbfordenes','invdbfdetordenes') ORDER BY t.name,i.index_id,ic.index_column_id;
'@
  $sqlMetadataReader = $sqlMetadataCommand.ExecuteReader()
  foreach ($sqlMetadataSection in @('modules', 'parameters', 'dependencies', 'foreignKeys', 'triggers', 'indexes')) {
    $sqlMetadataSectionRows = @()
    while ($sqlMetadataReader.Read()) {
      $sqlMetadataRow = [ordered]@{}
      for ($sqlMetadataIndex = 0; $sqlMetadataIndex -lt $sqlMetadataReader.FieldCount; $sqlMetadataIndex++) {
        $sqlMetadataValue = $sqlMetadataReader.GetValue($sqlMetadataIndex)
        $sqlMetadataRow[$sqlMetadataReader.GetName($sqlMetadataIndex)] = if ($sqlMetadataValue -is [DBNull]) { $null } else { $sqlMetadataValue }
      }
      $sqlMetadataSectionRows += [PSCustomObject]$sqlMetadataRow
    }
    $sqlMetadataResult[$sqlMetadataSection] = $sqlMetadataSectionRows
    $null = $sqlMetadataReader.NextResult()
  }
  $sqlMetadataReader.Close()
  $sqlMetadataResult.available = $true
  $sqlMetadataResult.columns = $sqlMetadataRows
}
catch {
  # Exception messages may include login identities; retain only the type.
  $sqlMetadataResult.errorType = $_.Exception.GetType().FullName
  $sqlMetadataFailure = $_.Exception
  while ($sqlMetadataFailure.InnerException) { $sqlMetadataFailure = $sqlMetadataFailure.InnerException }
  $sqlMetadataResult.innerErrorType = $sqlMetadataFailure.GetType().FullName
  if ($sqlMetadataFailure -is [System.Data.SqlClient.SqlException]) {
    $sqlMetadataResult.sqlErrorNumbers = @($sqlMetadataFailure.Errors | ForEach-Object { $_.Number })
  }
  $sqlMetadataResult.limitation = 'Configured target metadata could not be verified; no connection settings changed.'
}
finally {
  $sqlMetadataConnection.Dispose()
}
$sqlMetadataEvidencePath = Join-Path $PSScriptRoot 'evidence/remaining-effective-development-target.json'
$sqlMetadataResult | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $sqlMetadataEvidencePath -Encoding UTF8
[PSCustomObject]@{ Server = $sqlMetadataResult.server; Database = $sqlMetadataResult.database; Available = $sqlMetadataResult.available; ColumnCount = $sqlMetadataResult.columns.Count }
