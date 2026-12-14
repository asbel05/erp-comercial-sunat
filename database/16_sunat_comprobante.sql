USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'facturacion.COMPROBANTE', N'sunat_codigo_cdr') IS NULL
BEGIN
    ALTER TABLE facturacion.COMPROBANTE
        ADD sunat_codigo_cdr VARCHAR(30) NULL;
END
GO

IF COL_LENGTH(N'facturacion.COMPROBANTE', N'sunat_mensaje') IS NULL
BEGIN
    ALTER TABLE facturacion.COMPROBANTE
        ADD sunat_mensaje NVARCHAR(500) NULL;
END
GO

CREATE OR ALTER PROCEDURE facturacion.sp_RegistrarResultadoSunat
    @comprobante_id INT,
    @nuevo_estado_codigo VARCHAR(16),
    @sunat_codigo_cdr VARCHAR(30) = NULL,
    @sunat_mensaje NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @nuevo_estado_codigo = UPPER(NULLIF(TRIM(@nuevo_estado_codigo), ''));
    SET @sunat_codigo_cdr = NULLIF(TRIM(@sunat_codigo_cdr), '');
    SET @sunat_mensaje = NULLIF(TRIM(@sunat_mensaje), N'');

    IF @nuevo_estado_codigo IS NULL OR @nuevo_estado_codigo NOT IN ('PENDIENTE', 'EMITIDO', 'RECHAZADO')
        THROW 50042, N'El estado de resultado SUNAT debe ser PENDIENTE, EMITIDO o RECHAZADO.', 1;

    BEGIN TRAN;

    DECLARE @estado_actual_codigo VARCHAR(16);

    SELECT @estado_actual_codigo = ce.codigo
    FROM facturacion.COMPROBANTE c WITH (UPDLOCK, HOLDLOCK)
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    WHERE c.comprobante_id = @comprobante_id;

    IF @estado_actual_codigo IS NULL
        THROW 50040, N'El comprobante especificado no existe.', 1;

    IF @estado_actual_codigo <> 'PENDIENTE'
        THROW 50041, N'Solo se puede registrar resultado SUNAT para comprobantes en estado PENDIENTE.', 1;

    DECLARE @nuevo_estado_id TINYINT;

    SELECT @nuevo_estado_id = comprobante_estado_id
    FROM facturacion.COMPROBANTE_ESTADO
    WHERE codigo = @nuevo_estado_codigo;

    IF @nuevo_estado_id IS NULL
        THROW 50042, N'El estado de comprobante indicado no existe en el catálogo.', 1;

    UPDATE facturacion.COMPROBANTE
    SET
        comprobante_estado_id = @nuevo_estado_id,
        emitido_en = CASE WHEN @nuevo_estado_codigo = 'EMITIDO' THEN SYSUTCDATETIME() ELSE NULL END,
        sunat_codigo_cdr = @sunat_codigo_cdr,
        sunat_mensaje = @sunat_mensaje
    WHERE comprobante_id = @comprobante_id;

    COMMIT TRAN;

    SELECT
        c.comprobante_id,
        c.pedido_id,
        ce.codigo AS comprobante_estado_codigo,
        ce.nombre AS comprobante_estado_nombre,
        c.emitido_en,
        c.sunat_codigo_cdr,
        c.sunat_mensaje
    FROM facturacion.COMPROBANTE c
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    WHERE c.comprobante_id = @comprobante_id;
END
GO
