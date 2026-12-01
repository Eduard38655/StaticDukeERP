# Read-only inspection using Development SQL credentials and the endpoint explicitly supplied by the owner.
Add-Type -AssemblyName System.Data
$explicitRepo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
try {
  $explicitSettings=Get-Content -LiteralPath (Join-Path $explicitRepo 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  $explicitBuilder=[System.Data.SqlClient.SqlConnectionStringBuilder]::new($explicitSettings.ConnectionStrings.Duke)
  $explicitBuilder['Data Source']='.'
  $explicitBuilder['Persist Security Info']=$true
  $explicitBuilder['Pooling']=$false
  $explicitBuilder['Application Name']='SQL Server Management Studio'
  $explicitBuilder['Connect Timeout']=5
} catch { throw 'Unable to resolve authorized SQL credentials; no connection opened.' }
$explicitEvidence=[ordered]@{checkedUtc=[DateTime]::UtcNow.ToString('o');source='Explicit owner endpoint with Development SQL credentials; catalog SELECT only';databases=@()}
foreach($explicitDatabase in @('duke','duke2','duke_comun')) {
  $explicitBuilder['Initial Catalog']=$explicitDatabase
  $explicitConnection=[System.Data.SqlClient.SqlConnection]::new($explicitBuilder.ConnectionString)
  try {
    $explicitConnection.Open()
    $explicitCommand=$explicitConnection.CreateCommand()
    $explicitCommand.CommandTimeout=20
    $explicitCommand.CommandText=@'
SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name, DB_NAME() AS database_name;
SELECT s.name AS schema_name,o.name,o.type_desc,OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted,
       m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('P','FN','IF','TF','V','TR')
AND ((DB_NAME()='duke_comun' AND o.name LIKE '%Inventario%') OR o.name LIKE '%compra%' OR o.name LIKE '%orden%'
 OR o.name LIKE '%inventario%' OR o.name LIKE '%cuadre%' OR o.name LIKE '%secuencia%'
 OR o.name LIKE '%periodo_contable%' OR o.name LIKE '%auditoria_cancelacion%'
 OR o.name LIKE '%costo%' OR o.name LIKE '%calcula%') ORDER BY s.name,o.name;
SELECT s.name AS schema_name,t.name AS table_name,c.name AS column_name,ty.name AS type_name,
       c.max_length,c.precision,c.scale,c.is_nullable
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
WHERE t.name IN ('invdbfcuadrecaja','invdbfcuadrecaja_detalle','invdbfventas','cxcdbfingresos')
ORDER BY s.name,t.name,c.column_id;
'@
    $explicitReader=$explicitCommand.ExecuteReader()
    $explicitEntry=[ordered]@{database=$explicitDatabase;identity=@();modules=@();columns=@()}
    foreach($explicitSection in @('identity','modules','columns')) {
      $explicitRows=@()
      while($explicitReader.Read()) {
        $explicitRow=[ordered]@{}
        for($explicitIndex=0;$explicitIndex -lt $explicitReader.FieldCount;$explicitIndex++) {
          $explicitValue=$explicitReader.GetValue($explicitIndex)
          $explicitRow[$explicitReader.GetName($explicitIndex)]=if($explicitValue -is [DBNull]) {$null} else {$explicitValue}
        }
        $explicitRows+=[pscustomobject]$explicitRow
      }
      $explicitEntry[$explicitSection]=$explicitRows
      $null=$explicitReader.NextResult()
    }
    $explicitReader.Close()
    $explicitEvidence.databases+=[pscustomobject]$explicitEntry
    [pscustomobject]@{Database=$explicitDatabase;Modules=$explicitEntry.modules.Count;Columns=$explicitEntry.columns.Count}
  } catch { throw 'Authorized instance catalog inspection failed; no business procedures executed.' }
  finally {$explicitConnection.Dispose()}
}
$explicitEvidence | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/explicit-instance-workflows-2026-10-18.json') -Encoding UTF8
