# Catalog inspection only. Reuse the explicitly authorized Development resolver/probe.
. (Join-Path $PSScriptRoot 'verify_configured_sql_metadata.ps1') | Out-Null
$workflowResult = [ordered]@{ checkedUtc = [DateTime]::UtcNow.ToString('o'); server = $sqlMetadataBuilder.DataSource; database = $sqlMetadataBuilder.InitialCatalog; objects = @(); tables = @(); columns = @() }
$workflowConnection = New-Object System.Data.SqlClient.SqlConnection($sqlMetadataBuilder.ConnectionString)
try {
  $workflowConnection.Open()
  $workflowCommand = $workflowConnection.CreateCommand()
  $workflowCommand.CommandTimeout = 20
  $workflowCommand.CommandText = @'
SELECT DB_NAME() AS database_name, s.name AS schema_name, o.name, o.type_desc,
       OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted, m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('P','FN','IF','TF','V','TR')
AND (m.definition LIKE '%inventarioinicial%' OR m.definition LIKE '%cuadrecaja%'
 OR m.definition LIKE '%invdbfdetordenes%' OR m.definition LIKE '%invdbfordenes%'
 OR o.name LIKE '%secuencia%' OR o.name LIKE '%periodo_contable%'
 OR o.name LIKE '%auditoria_cancelacion%' OR o.name LIKE '%costo%'
 OR o.name LIKE '%calcula%' OR o.name LIKE '%conversion%')
UNION ALL
SELECT 'duke_comun', s.name COLLATE DATABASE_DEFAULT, o.name COLLATE DATABASE_DEFAULT,
       o.type_desc COLLATE DATABASE_DEFAULT, OBJECTPROPERTYEX(o.object_id,'IsEncrypted'),
       m.definition COLLATE DATABASE_DEFAULT
FROM duke_comun.sys.objects o JOIN duke_comun.sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN duke_comun.sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('P','FN','IF','TF','V','TR')
AND (m.definition LIKE '%inventarioinicial%' OR m.definition LIKE '%cuadrecaja%'
 OR o.name LIKE '%costo%' OR o.name LIKE '%calcula%' OR o.name LIKE '%conversion%')
ORDER BY database_name,name;
SELECT DB_NAME() AS database_name,s.name AS schema_name,t.name FROM sys.tables t
JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE t.is_ms_shipped=0
UNION ALL SELECT 'duke_comun',s.name COLLATE DATABASE_DEFAULT,t.name COLLATE DATABASE_DEFAULT
FROM duke_comun.sys.tables t JOIN duke_comun.sys.schemas s ON s.schema_id=t.schema_id WHERE t.is_ms_shipped=0;
SELECT 'duke_comun' AS database_name,t.name AS table_name,c.name AS column_name,ty.name AS type_name,
       c.max_length,c.precision,c.scale,c.is_nullable
FROM duke_comun.sys.tables t JOIN duke_comun.sys.columns c ON c.object_id=t.object_id
JOIN duke_comun.sys.types ty ON ty.user_type_id=c.user_type_id
WHERE t.name LIKE '%sucursal%' OR t.name LIKE '%almacen%' OR t.name LIKE '%existencia%'
 OR t.name LIKE '%unidad%' OR t.name LIKE '%moneda%' OR t.name LIKE '%inventarioinicial%'
ORDER BY t.name,c.column_id;
'@
  $workflowReader = $workflowCommand.ExecuteReader()
  foreach ($workflowSection in @('objects','tables','columns')) {
    $workflowRows = @()
    while ($workflowReader.Read()) {
      $workflowRow = [ordered]@{}
      for ($workflowIndex=0; $workflowIndex -lt $workflowReader.FieldCount; $workflowIndex++) {
        $workflowValue=$workflowReader.GetValue($workflowIndex)
        $workflowRow[$workflowReader.GetName($workflowIndex)] = if ($workflowValue -is [DBNull]) { $null } else { $workflowValue }
      }
      $workflowRows += [PSCustomObject]$workflowRow
    }
    $workflowResult[$workflowSection]=$workflowRows
    $null=$workflowReader.NextResult()
  }
  $workflowReader.Close()
  $workflowResult | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/workflow-dependency-catalog.json') -Encoding UTF8
  [PSCustomObject]@{ Server=$workflowResult.server; Database=$workflowResult.database; Modules=$workflowResult.objects.Count; Tables=$workflowResult.tables.Count; Columns=$workflowResult.columns.Count }
}
catch {
  # Never return provider exception messages, which can include identities.
  throw 'Read-only workflow catalog inspection failed; no business procedure executed.'
}
finally { $workflowConnection.Dispose() }
