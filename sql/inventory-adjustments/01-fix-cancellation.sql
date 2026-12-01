-- Review-only deployment script; do not run automatically.
-- Target: duke on the verified L instance. Preserve a backup of the current definition.
-- Apply only in an explicitly authorized database, then verify quantities, audit, permissions and rollback.
-- Derived from the inspected definition; quantity, direction, description and atomic status transition are corrected.
ALTER PROCEDURE [dbo].[pa_inv_ajustes_cancelacion]

		@Numaju				VARCHAR(10)						,
		@Notcan				VARCHAR(100)					,
		@Feccan				DATE							,
		@Usucan				INT						 		,
		@Codanu				TINYINT							,
		@Sucursal			TINYINT							


----WITH ENCRYPTION

AS


-- DukeERP_AdjustmentCancellation_v1: reverse Canven with the opposite direction.
SET NOCOUNT ON	;


DECLARE 
			@cHora							VARCHAR(10)		= CONVERT(VARCHAR, GETDATE(), 108) 		,
			@Codtra							VARCHAR(10)												,
			@Desaju							VARCHAR(100)											,

			@Fecha_ajuste					DATE													,

			@Moneda							INT				= 1										,
			@idRegistro_cancelacion			INT				= 0										,
			@Estatus_periodo_contable		SMALLINT												,
			@Almacen						tinyint													,
			@Tipo_ajuste					tinyint													,

			@Permiso_fecha_anterior			BIT				= 'false' 								,
			@lError							BIT				= 'false' 								,
			@cMensajesError					VARCHAR(MAX)	= '' 									,
			@cfecha_registro				DATEtime		= GETDATE()								;





--------------- Validaciones
IF ( @Numaju = ''  or @Numaju is null ) 
BEGIN 
	SET @cMensajesError = @cMensajesError + 'El número de ajuste no es válido.' + CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF ( @Feccan = '' ) or ( @Feccan IS NULL ) 
BEGIN 
	SET @cMensajesError = @cMensajesError + 'La fecha de cancelación no es válida.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF ( @Usucan <= 0 ) or ( @Usucan IS NULL ) 
BEGIN 
	SET @cMensajesError = @cMensajesError + 'El código del usuario que registra la cancelación no es válido.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF ( @Notcan = '' ) or ( @Notcan IS NULL ) 
BEGIN 
	SET @cMensajesError = @cMensajesError + 'El concepto de cancelación no es válido.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF ( @Sucursal = '' ) or ( @Sucursal IS NULL ) 
BEGIN 
	SET @cMensajesError = @cMensajesError + 'La código de la sucursal no es válido.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF EXISTS( SELECT Numaju from invdbfajustes where Numaju = @Numaju and nulo = 1 )
BEGIN 
	SET @cMensajesError = @cMensajesError + 'Esta ajuste ya está cancelado.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END

IF NOT EXISTS( SELECT Numaju from invdbfajustes where Numaju = @Numaju)
BEGIN 
	SET @cMensajesError = @cMensajesError + 'El número de ajuste no existe.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END


------ Validar que el usuario exista 
IF NOT EXISTS ( SELECT codemp from nomdbfempleados where codemp = @Usucan )
BEGIN 
	SET @cMensajesError = @cMensajesError + 'El código del empleado no existe.'	+ CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END
------------------------------------------------------------------------------------------------------------------------




------ Capturar datos de la ajuste 
SELECT	@Fecha_ajuste				= Fecaju	,
		@Codtra						= Codtra	,
		@Desaju						= comaju	,
		@Almacen					= Codalm	,
		@Tipo_ajuste				= Funtip			--- 1 = Entrada  2 = Salida
FROM invdbfajustes AS aju 
	inner join invdbftipos as tip on aju.codaju = tip.codtip 
where Numaju		= @Numaju



------ Validar Periodo contable 
SELECT  @Estatus_periodo_contable = dbo.fun_gen_obtener_estatus_periodo_contable( @Fecha_ajuste)  ; 
IF @Estatus_periodo_contable <> 0
BEGIN 
	IF @Estatus_periodo_contable = 1
	BEGIN 
		SET @cMensajesError = @cMensajesError + 'El periodo contable esta cerrado, no se puede cancelar.'	+ CHAR(13) +	CHAR(10)	; 
		SET @lError = 'true'  ;
	END

	IF @Estatus_periodo_contable  = -1 
	BEGIN 
		SET @cMensajesError = @cMensajesError + 'El periodo contable no existe.'	+ CHAR(13) +	CHAR(10)	;
		SET @lError = 'true'  ;
	END
END
------------------------------------------------------------------------------------------------------------------------


------ Valida permisos para cancelar registros de fechas anteriores 
Select @Permiso_fecha_anterior = Valor from nomdbfpermisos2 where CodEmp = @Usucan And Numero = 9

IF @Permiso_fecha_anterior <> 1 and @Fecha_ajuste <> convert(VARCHAR, GETDATE()	, 112)
BEGIN 
	SET @cMensajesError = @cMensajesError + 'No tiene permisos para cancelar registros de fechas anteriores.' + CHAR(13) +	CHAR(10)	;
	SET @lError = 'true'  ;
END
------------------------------------------------------------------------------------------------------------------------


IF ( @lError = 'true' ) 
BEGIN
	SELECT '' as Retorno, @cMensajesError as cErrorMessage ;
	RETURN 
END
------- Fin de Validaciones --------------------------------------------



BEGIN TRANSACTION	

	BEGIN TRY 


		
		----------------------------------------------------------------------------------------------------
		-- Actualizar el status de la ajuste como nulo 
		----------------------------------------------------------------------------------------------------
		UPDATE invdbfajustes SET 
				Nulo		= 1,
				FecCan		= @Feccan	,
				NotCan		= @Notcan	,
				UsuCan		= @Usucan	

		WHERE	Numaju		= @Numaju AND Nulo = 0


		IF @@ROWCOUNT <= 0 
		BEGIN
			ROLLBACK TRANSACTION	;
			RAISERROR ('No se pudo actualizar el estatus en la tabla de ajuste.', 16, 1);  
		END
		----------------------------------------------------------------------------------------------------




		----------------------------------------------------------------------------------------------------
		-- Salvar en la tabla de auditoria Bitacora
		----------------------------------------------------------------------------------------------------
		EXECUTE pa_gen_auditoria_cancelacion
				@idRegistro					= @idRegistro_cancelacion	OUTPUT	,
				@Idusuario 					= @Usucan							,
				@Idmodulo 					= 1									,
				@Proceso 					= 'AJUSTE INVENTARIO'							,
				@Funcion					= 'CANCELACION'						,		
				@nota 						= @Notcan							,	
				@documento 					= @Numaju							,
				@codigo 					= 0									;
		----------------------------------------------------------------------------------------------------




		----------------------------------------------------------------------------------------------------
		-- Si tiene una entrada a contabilidad 
		----------------------------------------------------------------------------------------------------
		IF @Codtra <> '' 
		BEGIN 
			UPDATE condbfregistros set 
				Nulo		= 1			,
				FecCan		= @Feccan	,
				NotCan		= @Notcan	,
				UsuCan		= @Usucan	
			Where NumReg	= @Codtra

			UPDATE invdbfajustes set codtra = '' Where codtra = @Codtra
		END 
		----------------------------------------------------------------------------------------------------


		----------------------------------------------------------------------------------------------------
		-- Crea variable de XML para parametro en movimiento inventario
		----------------------------------------------------------------------------------------------------
		DECLARE @Direccion_inversa tinyint = CASE WHEN @Tipo_ajuste = 1 THEN 2 ELSE 1 END;
		DECLARE @cDetalle_xml XML = 
		(
			SELECT Codpro, Coduni, Canven AS Cantidad, preven AS Precio, Moncos, Contenido, 0 AS Tasa_itbis
			FROM invdbfdetajustes AS det
			WHERE Numaju = @Numaju
			FOR XML PATH('Detalle'), ROOT('Encabezado')
		);
		


		-------------------- Procedimiento para el control del inventario
		EXECUTE	pa_inv_registros
				  @cDetalle_xml			= @cDetalle_xml
				, @cnumero_documento	= @Numaju
				, @cfecha				= @Fecha_ajuste
				, @cDescripcion			= @Desaju
				, @nAlmacen				= @Almacen
				, @nSucursal			= @Sucursal
				, @cTipoDocumento		= 'CANC. AJUSTE'
				, @Entrada_salida		= @Direccion_inversa					---- 1 Entrada,			2 = Salida
		---------------------------------------------------------------------------



		IF @@TRANCOUNT > 0 
			COMMIT TRANSACTION	;


	SELECT @Numaju as Retorno	;

END TRY 

BEGIN CATCH

	IF @@TRANCOUNT > 0 
		ROLLBACK TRANSACTION	;

	DECLARE @nError_Line						INT				= ERROR_LINE()				,
			@cerror_message						VARCHAR(MAX)	= ERROR_MESSAGE()			,
			@cNombre_Procedimiento_Almacenado	VARCHAR(200)	= OBJECT_NAME(@@PROCID)	 	,
			@nError_Numero						INT				= ERROR_NUMBER()			;


	SELECT '' as Retorno
			, ERROR_NUMBER() 			AS 	cErrorNumber  
			, ERROR_SEVERITY()			AS 	cErrorSeverity 
			, ERROR_STATE() 			AS 	cErrorState
			, OBJECT_NAME(@@PROCID)		AS 	cErrorProcedure 
			, ERROR_LINE() 				AS 	cErrorLine
			, ERROR_MESSAGE() 			AS 	cErrorMessage	;


END CATCH
