# Read-only metadata inspection, explicit owner endpoint, Development credentials kept in memory.
Add-Type -AssemblyName System.Data
$openingRepo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
try {
  $openingSettings = Get-Content -LiteralPath (Join-Path $openingRepo 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  $openingBuilder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($openingSettings.ConnectionStrings.Duke)
  $openingBuilder['Data Source'] = '.'
  $openingBuilder['Pooling'] = $false
  $openingBuilder['Connect Timeout'] = 5
} catch { throw 'Authorized Development credentials unavailable.' }
$openingEvidence = [ordered]@{ checkedUtc = [DateTime]::UtcNow.ToString('o'); source = 'Explicit owner endpoint; catalog SELECT only'; databases = @() }
foreach ($openingDatabase in @('duke', 'duke2', 'duke_comun')) {
  $openingBuilder['Initial Catalog'] = $openingDatabase
  $openingConnection = [System.Data.SqlClient.SqlConnection]::new($openingBuilder.ConnectionString)
  try {
    $openingConnection.Open()
    $openingCommand = $openingConnection.CreateCommand()
    $openingCommand.CommandTimeout = 20
    $openingCommand.CommandText = @'
SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name, DB_NAME() AS database_name;
SELECT s.name AS schema_name, o.name, o.type_desc, OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted, m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('P','FN','IF','TF','V','TR')
AND (m.definition LIKE '%inventarioinicial%' OR m.definition LIKE '%canant%'
 OR m.definition LIKE '%conant%' OR o.name LIKE '%cierre%'
 OR o.name LIKE '%existencia%' OR o.name LIKE '%productos_almacen%')
ORDER BY s.name,o.name;
SELECT s.name AS schema_name, t.name AS table_name,c.name AS column_name,ty.name AS type_name,
 c.max_length,c.precision,c.scale,c.is_nullable,dc.definition AS default_definition
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial','invdbfexistencia','invdbfalmacenes','invdbfregistros','invdbfproductos','invdbfunidades','invdbfpro_unidades')
ORDER BY t.name,c.column_id;
SELECT t.name AS table_name,i.name AS index_name,i.is_unique,i.is_primary_key,c.name AS column_name,ic.key_ordinal
FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial','invdbfexistencia','invdbfalmacenes','invdbfregistros','invdbfproductos','invdbfunidades','invdbfpro_unidades')
ORDER BY t.name,i.index_id,ic.key_ordinal;
SELECT OBJECT_SCHEMA_NAME(parent_id) AS schema_name,OBJECT_NAME(parent_id) AS table_name,name,is_disabled
FROM sys.triggers WHERE parent_id IN (
 SELECT object_id FROM sys.tables WHERE name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial','invdbfexistencia','invdbfalmacenes'));
SELECT fk.name, OBJECT_SCHEMA_NAME(fk.parent_object_id) AS parent_schema,OBJECT_NAME(fk.parent_object_id) AS parent_table,
 OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS referenced_schema,OBJECT_NAME(fk.referenced_object_id) AS referenced_table,
 fk.delete_referential_action_desc,fk.update_referential_action_desc
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN (OBJECT_ID('dbo.Invdbfinventarioinicial'),OBJECT_ID('dbo.Invdbfdetinventarioinicial'))
 OR fk.referenced_object_id IN (OBJECT_ID('dbo.Invdbfinventarioinicial'),OBJECT_ID('dbo.Invdbfdetinventarioinicial'));
'@
    $openingReader = $openingCommand.ExecuteReader()
    $openingEntry = [ordered]@{ database = $openingDatabase }
    foreach ($openingSection in @('identity','modules','columns','indexes','triggers','foreignKeys')) {
      $openingRows = @()
      while ($openingReader.Read()) {
        $openingRow = [ordered]@{}
        for ($openingIndex = 0; $openingIndex -lt $openingReader.FieldCount; $openingIndex++) {
          $openingValue = $openingReader.GetValue($openingIndex)
          $openingRow[$openingReader.GetName($openingIndex)] = if ($openingValue -is [DBNull]) { $null } else { $openingValue }
        }
        $openingRows += [pscustomobject]$openingRow
      }
      $openingEntry[$openingSection] = $openingRows
      $null = $openingReader.NextResult()
    }
    $openingReader.Dispose()
    $openingEvidence.databases += [pscustomobject]$openingEntry
    [pscustomobject]@{ Database = $openingDatabase; Modules = $openingEntry.modules.Count; Columns = $openingEntry.columns.Count }
  } catch { throw 'Read-only opening inventory catalog inspection failed.' }
  finally { $openingConnection.Dispose() }
}
$openingEvidence | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/opening-dependencies-2026-10-18.json') -Encoding UTF8
