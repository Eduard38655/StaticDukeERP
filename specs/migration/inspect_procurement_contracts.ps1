. (Join-Path $PSScriptRoot 'verify_configured_sql_metadata.ps1') | Out-Null
$procurementBuilder = $sqlMetadataBuilder

$procurementEvidence = [ordered]@{ checkedUtc = [DateTime]::UtcNow.ToString('o'); source = 'Effective Development; metadata SELECT and sanitized aggregate catalog/configuration checks only'; server = $procurementBuilder.DataSource; database = $procurementBuilder.InitialCatalog; modules = @(); columns = @(); indexes = @(); sequences = @(); triggers = @() }
$procurementConnection = [System.Data.SqlClient.SqlConnection]::new($procurementBuilder.ConnectionString)
try {
  $procurementConnection.Open()
  $procurementCommand = $procurementConnection.CreateCommand()
  $procurementCommand.CommandTimeout = 20
  $procurementCommand.CommandText = @'
SELECT s.name AS schema_name,o.name,o.type_desc,OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted,
       LEN(m.definition) AS definition_length,m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.type IN ('P','V','FN','IF','TF') AND
 (o.name LIKE '%calcu%' OR o.name LIKE '%cost%' OR o.name LIKE '%itbi%'
  OR o.name LIKE '%compra%' OR o.name LIKE '%orden%' OR o.name='pa_gen_genera_secuencia'
  OR m.definition LIKE '%invdbfdetordenes%' OR m.definition LIKE '%canrec%'
  OR m.definition LIKE '%invdbfproductosunidad%')
ORDER BY o.name;
SELECT 'duke_comun' AS database_name,t.name COLLATE DATABASE_DEFAULT AS table_name,c.name COLLATE DATABASE_DEFAULT AS column_name,ty.name COLLATE DATABASE_DEFAULT AS type_name,c.max_length,c.precision,c.scale,c.is_nullable
FROM duke_comun.sys.tables t JOIN duke_comun.sys.columns c ON c.object_id=t.object_id
JOIN duke_comun.sys.types ty ON ty.user_type_id=c.user_type_id
WHERE t.name IN ('invdbfproductosunidad','InvdbfProductos','invdbfunidades','invdbftasa_itbis')
UNION ALL
SELECT DB_NAME(),t.name,c.name,ty.name,c.max_length,c.precision,c.scale,c.is_nullable
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
WHERE t.name IN ('invdbfordenes','invdbfdetordenes','invdbfcompras','invdbfdetcompras','invdbfdevcompras','invdbfdetdevcompras','Invdbfsecuencias','cxpdbfsuplidor','invdbfmonedas')
ORDER BY database_name,table_name,column_name;
SELECT t.name AS table_name,i.name AS index_name,i.is_unique,i.is_primary_key,ic.key_ordinal,c.name AS column_name
FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.name IN ('invdbfordenes','invdbfdetordenes','invdbfcompras','invdbfdetcompras','invdbfdevcompras','invdbfdetdevcompras','Invdbfsecuencias')
ORDER BY t.name,i.name,ic.key_ordinal;
SELECT numero,sucursal,COUNT(*) AS matching_rows,
 MIN(CASE WHEN ultsec BETWEEN 0 AND 999999998 THEN 1 ELSE 0 END) AS counter_within_range
FROM dbo.Invdbfsecuencias WHERE numero IN (5,6,7,45) GROUP BY numero,sucursal ORDER BY numero,sucursal;
SELECT tr.name AS trigger_name,OBJECT_NAME(tr.parent_id) AS parent_name,tr.is_disabled,m.definition
FROM sys.triggers tr LEFT JOIN sys.sql_modules m ON m.object_id=tr.object_id
WHERE tr.parent_id IN (SELECT object_id FROM sys.tables WHERE name IN ('invdbfordenes','invdbfdetordenes','invdbfcompras','invdbfdetcompras','invdbfdevcompras','invdbfdetdevcompras','Invdbfsecuencias'));
'@
  $procurementReader = $procurementCommand.ExecuteReader()
  foreach ($procurementSection in @('modules','columns','indexes','sequences','triggers')) {
    $procurementRows = @()
    while ($procurementReader.Read()) {
      $procurementRow = [ordered]@{}
      for ($procurementIndex=0; $procurementIndex -lt $procurementReader.FieldCount; $procurementIndex++) {
        $procurementCell = $procurementReader.GetValue($procurementIndex)
        $procurementRow[$procurementReader.GetName($procurementIndex)] = if ($procurementCell -is [DBNull]) { $null } else { $procurementCell }
      }
      $procurementRows += [pscustomobject]$procurementRow
    }
    $procurementEvidence[$procurementSection] = $procurementRows
    $null = $procurementReader.NextResult()
  }
  $procurementReader.Close()
  $procurementEvidence | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/procurement-deep-contracts.json') -Encoding UTF8
  $procurementEvidence.modules | Select-Object name,type_desc,definition_length
  [pscustomobject]@{ ModuleCount=$procurementEvidence.modules.Count; ColumnCount=$procurementEvidence.columns.Count; IndexColumnCount=$procurementEvidence.indexes.Count; TriggerCount=$procurementEvidence.triggers.Count }
} catch { throw 'Read-only procurement metadata investigation failed; no business procedure executed. Details suppressed to protect connection information.' }
finally { $procurementConnection.Dispose() }
