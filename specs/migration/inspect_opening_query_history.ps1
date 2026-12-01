# Read query history only. Never execute captured statements or persist SQL literals.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$historyRepo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
try {
  $historySettings = Get-Content -LiteralPath (Join-Path $historyRepo 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  $historyBuilder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($historySettings.ConnectionStrings.Duke)
  $historyBuilder['Data Source'] = '.'
  $historyBuilder.Pooling = $false
  $historyBuilder.ConnectTimeout = 5
} catch { throw 'Authorized Development configuration unavailable; no connection opened.' }

function Protect-QueryText([string]$Value) {
  $masked = [regex]::Replace($Value, "(?is)(?:N)?'(?:''|[^'])*'", "'[literal]'")
  $masked = [regex]::Replace($masked, '(?s)/\*.*?\*/|--[^\r\n]*', '')
  $masked = [regex]::Replace($masked, '(?i)0x[0-9a-f]+', '[hex]')
  $masked = [regex]::Replace($masked, '(?<![a-zA-Z_])\d+(?:\.\d+)?', '[number]')
  return $masked
}

$historyEvidence = [ordered]@{ checkedUtc = [DateTime]::UtcNow.ToString('o'); source = 'Owner-selected endpoint; query cache and Query Store SELECTs; literals/comments masked before export'; cache = @(); queryStore = @() }
$historyBuilder.InitialCatalog = 'duke'
$historyConnection = [System.Data.SqlClient.SqlConnection]::new($historyBuilder.ConnectionString)
try {
  $historyConnection.Open()
  $historyCommand = $historyConnection.CreateCommand()
  $historyCommand.CommandTimeout = 15
  $historyCommand.CommandText = @'
SELECT TOP (300) DB_NAME(t.dbid) AS database_name, t.text AS query_text
FROM sys.dm_exec_cached_plans p CROSS APPLY sys.dm_exec_sql_text(p.plan_handle) t
WHERE t.objectid IS NULL
 AND (t.text LIKE '%Canant%' OR t.text LIKE '%Conant%' OR t.text LIKE '%Conpro%' OR t.text LIKE '%Invdbfdetinventarioinicial%')
 AND t.text NOT LIKE '%sys.sql_modules%' AND t.text NOT LIKE '%sys.objects%'
 AND t.text NOT LIKE '%dm_exec_%' AND t.text NOT LIKE '%query_store%';
'@
  try {
    $historyReader = $historyCommand.ExecuteReader()
    while ($historyReader.Read()) {
      $historyEvidence.cache += [pscustomobject]@{ database = [string]$historyReader['database_name']; sanitizedText = Protect-QueryText ([string]$historyReader['query_text']) }
    }
    $historyReader.Close()
  } catch {
    $historyEvidence.cacheUnavailable = $true
    if ($historyReader -and -not $historyReader.IsClosed) { $historyReader.Close() }
  }
} finally { $historyConnection.Dispose() }

foreach ($historyDatabase in @('duke','duke2','duke_comun')) {
  $historyBuilder.InitialCatalog = $historyDatabase
  $historyConnection = [System.Data.SqlClient.SqlConnection]::new($historyBuilder.ConnectionString)
  $historyEntry = [ordered]@{ database = $historyDatabase; actualState = $null; statements = @() }
  try {
    $historyConnection.Open()
    $historyCommand = $historyConnection.CreateCommand()
    $historyCommand.CommandTimeout = 15
    $historyCommand.CommandText = @'
SELECT actual_state_desc FROM sys.database_query_store_options;
SELECT TOP (300) q.object_id, qt.query_sql_text
FROM sys.query_store_query_text qt JOIN sys.query_store_query q ON q.query_text_id=qt.query_text_id
WHERE q.object_id=0 AND
 (qt.query_sql_text LIKE '%Canant%' OR qt.query_sql_text LIKE '%Conant%' OR qt.query_sql_text LIKE '%Conpro%' OR qt.query_sql_text LIKE '%Invdbfdetinventarioinicial%')
 AND qt.query_sql_text NOT LIKE '%sys.sql_modules%' AND qt.query_sql_text NOT LIKE '%sys.objects%'
 AND qt.query_sql_text NOT LIKE '%dm_exec_%' AND qt.query_sql_text NOT LIKE '%query_store%'
ORDER BY q.query_id DESC;
'@
    $historyReader = $historyCommand.ExecuteReader()
    if ($historyReader.Read()) { $historyEntry.actualState = [string]$historyReader['actual_state_desc'] }
    $null = $historyReader.NextResult()
    while ($historyReader.Read()) { $historyEntry.statements += Protect-QueryText ([string]$historyReader['query_sql_text']) }
    $historyReader.Close()
  } catch { $historyEntry.unavailable = $true }
  finally { $historyConnection.Dispose() }
  $historyEvidence.queryStore += [pscustomobject]$historyEntry
}
$historyEvidence | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/opening-query-history-2026-10-18.json') -Encoding UTF8
[pscustomobject]@{ CacheMatches=$historyEvidence.cache.Count; CacheUnavailable=$historyEvidence.cacheUnavailable; QueryStoreMatches=(@($historyEvidence.queryStore | ForEach-Object { $_.statements }).Count) }
