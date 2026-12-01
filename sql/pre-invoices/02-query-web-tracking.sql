-- Ejecutar en la misma base empresarial donde se creó dbo.PrefacturasWeb.
-- NULL omite el filtro. Las fechas son UTC; @HastaUtc es exclusivo.
DECLARE @NumeroPrefactura int = NULL;
DECLARE @UsuarioCreador int = NULL;
DECLARE @DesdeUtc datetime2(3) = NULL;
DECLARE @HastaUtc datetime2(3) = NULL;

SELECT
    Id,
    Empresa,
    NumeroPrefactura,
    UsuarioCreador,
    FechaCreacionUtc
FROM dbo.PrefacturasWeb
WHERE (@NumeroPrefactura IS NULL OR NumeroPrefactura = @NumeroPrefactura)
  AND (@UsuarioCreador IS NULL OR UsuarioCreador = @UsuarioCreador)
  AND (@DesdeUtc IS NULL OR FechaCreacionUtc >= @DesdeUtc)
  AND (@HastaUtc IS NULL OR FechaCreacionUtc < @HastaUtc)
ORDER BY FechaCreacionUtc DESC, Id DESC;
