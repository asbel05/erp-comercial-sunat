USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE facturacion.sp_ListarComprobantes
    @busqueda NVARCHAR(160) = NULL,
    @tienda_id INT = NULL,
    @tipo_comprobante VARCHAR(8) = NULL,
    @comprobante_estado_codigo VARCHAR(16) = NULL,
    @fecha_desde DATE = NULL,
    @fecha_hasta DATE = NULL,
    @pagina INT = 1,
    @tamano_pagina INT = 25
AS
BEGIN
    SET NOCOUNT ON;

    SET @busqueda = NULLIF(TRIM(@busqueda), N'');
    SET @tipo_comprobante = UPPER(NULLIF(TRIM(@tipo_comprobante), ''));
    SET @comprobante_estado_codigo = UPPER(NULLIF(TRIM(@comprobante_estado_codigo), ''));

    IF @pagina IS NULL OR @pagina < 1 SET @pagina = 1;
    IF @tamano_pagina IS NULL OR @tamano_pagina < 1 SET @tamano_pagina = 25;
    IF @tamano_pagina > 100 SET @tamano_pagina = 100;

    DECLARE @patron_texto NVARCHAR(162) = CASE WHEN @busqueda IS NOT NULL THEN N'%' + @busqueda + N'%' END;
    DECLARE @patron_codigo VARCHAR(162) = CASE WHEN @busqueda IS NOT NULL THEN '%' + CAST(@busqueda AS VARCHAR(160)) + '%' END;
    DECLARE @desde_utc DATETIME2 = CASE WHEN @fecha_desde IS NOT NULL THEN DATEADD(HOUR, 5, CAST(@fecha_desde AS DATETIME2)) END;
    DECLARE @hasta_utc DATETIME2 = CASE WHEN @fecha_hasta IS NOT NULL THEN DATEADD(HOUR, 5, DATEADD(DAY, 1, CAST(@fecha_hasta AS DATETIME2))) END;

    DECLARE @total_registros INT = 0;
    DECLARE @total_pendientes INT = 0;
    DECLARE @total_emitidos INT = 0;
    DECLARE @total_rechazados INT = 0;

    SELECT
        @total_registros = COUNT(1),
        @total_pendientes = ISNULL(SUM(CASE WHEN ce.codigo = 'PENDIENTE' THEN 1 ELSE 0 END), 0),
        @total_emitidos = ISNULL(SUM(CASE WHEN ce.codigo = 'EMITIDO' THEN 1 ELSE 0 END), 0),
        @total_rechazados = ISNULL(SUM(CASE WHEN ce.codigo = 'RECHAZADO' THEN 1 ELSE 0 END), 0)
    FROM facturacion.COMPROBANTE c
    INNER JOIN facturacion.SERIE_COMPROBANTE sc ON c.serie_comprobante_id = sc.serie_comprobante_id
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    INNER JOIN ventas.PEDIDO p ON c.pedido_id = p.pedido_id
    WHERE (@tienda_id IS NULL OR p.tienda_id = @tienda_id)
      AND (@tipo_comprobante IS NULL OR sc.tipo = @tipo_comprobante)
      AND (@comprobante_estado_codigo IS NULL OR ce.codigo = @comprobante_estado_codigo)
      AND (@desde_utc IS NULL OR p.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR p.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR (sc.serie + '-' + RIGHT('00000000' + CAST(c.correlativo AS VARCHAR(10)), 8)) LIKE @patron_codigo
          OR (sc.serie + '-' + CAST(c.correlativo AS VARCHAR(10))) LIKE @patron_codigo
          OR ('PED-' + RIGHT('000000' + CAST(p.pedido_id AS VARCHAR(10)), 6)) LIKE @patron_codigo
          OR c.receptor_numero_doc LIKE @patron_codigo
          OR c.receptor_nombre LIKE @patron_texto
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        c.comprobante_id,
        c.pedido_id,
        sc.tipo AS tipo_comprobante,
        sc.serie,
        c.correlativo,
        ce.codigo AS comprobante_estado_codigo,
        ce.nombre AS comprobante_estado_nombre,
        c.emitido_en,
        c.sunat_codigo_cdr,
        c.sunat_mensaje,
        c.receptor_tipo_doc,
        c.receptor_numero_doc,
        c.receptor_nombre,
        p.registrado_en,
        p.moneda,
        p.subtotal,
        p.igv,
        p.total,
        pe.codigo AS pedido_estado_codigo,
        pe.nombre AS pedido_estado_nombre,
        t.tienda_id,
        t.codigo AS tienda_codigo,
        t.nombre AS tienda_nombre,
        v.codigo_vendedor,
        u.nombre AS vendedor_nombre
    FROM facturacion.COMPROBANTE c
    INNER JOIN facturacion.SERIE_COMPROBANTE sc ON c.serie_comprobante_id = sc.serie_comprobante_id
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    INNER JOIN ventas.PEDIDO p ON c.pedido_id = p.pedido_id
    INNER JOIN ventas.PEDIDO_ESTADO pe ON p.pedido_estado_id = pe.pedido_estado_id
    INNER JOIN ventas.TIENDA t ON p.tienda_id = t.tienda_id
    INNER JOIN ventas.VENDEDOR v ON p.vendedor_id = v.vendedor_id
    INNER JOIN seguridad.USUARIO u ON v.usuario_id = u.usuario_id
    WHERE (@tienda_id IS NULL OR p.tienda_id = @tienda_id)
      AND (@tipo_comprobante IS NULL OR sc.tipo = @tipo_comprobante)
      AND (@comprobante_estado_codigo IS NULL OR ce.codigo = @comprobante_estado_codigo)
      AND (@desde_utc IS NULL OR p.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR p.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR (sc.serie + '-' + RIGHT('00000000' + CAST(c.correlativo AS VARCHAR(10)), 8)) LIKE @patron_codigo
          OR (sc.serie + '-' + CAST(c.correlativo AS VARCHAR(10))) LIKE @patron_codigo
          OR ('PED-' + RIGHT('000000' + CAST(p.pedido_id AS VARCHAR(10)), 6)) LIKE @patron_codigo
          OR c.receptor_numero_doc LIKE @patron_codigo
          OR c.receptor_nombre LIKE @patron_texto
      )
    ORDER BY c.comprobante_id DESC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina,
        @total_pendientes AS total_pendientes,
        @total_emitidos AS total_emitidos,
        @total_rechazados AS total_rechazados;
END
GO

CREATE OR ALTER PROCEDURE facturacion.sp_ReservarEnvioSunat
    @comprobante_id INT,
    @envio_token UNIQUEIDENTIFIER,
    @minutos_expiracion INT = 2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @envio_token IS NULL
        THROW 50042, N'La reserva de envío SUNAT requiere un token de operación válido.', 1;

    IF @minutos_expiracion IS NULL OR @minutos_expiracion < 1
        SET @minutos_expiracion = 2;

    BEGIN TRAN;

    DECLARE @estado_actual_codigo VARCHAR(16);
    DECLARE @envio_iniciado_en DATETIME2;

    SELECT
        @estado_actual_codigo = ce.codigo,
        @envio_iniciado_en = c.envio_iniciado_en
    FROM facturacion.COMPROBANTE c WITH (UPDLOCK, HOLDLOCK)
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    WHERE c.comprobante_id = @comprobante_id;

    IF @estado_actual_codigo IS NULL
        THROW 50040, N'El comprobante especificado no existe.', 1;

    IF @estado_actual_codigo = 'ENVIANDO'
    BEGIN
        IF @envio_iniciado_en IS NOT NULL
           AND DATEDIFF(SECOND, @envio_iniciado_en, SYSUTCDATETIME()) < (@minutos_expiracion * 60)
            THROW 50043, N'El comprobante ya se encuentra en proceso de envío a SUNAT.', 1;
    END
    ELSE IF @estado_actual_codigo <> 'PENDIENTE'
    BEGIN
        THROW 50041, N'Solo se puede enviar a SUNAT un comprobante en estado PENDIENTE.', 1;
    END

    DECLARE @estado_enviando_id TINYINT;

    SELECT @estado_enviando_id = comprobante_estado_id
    FROM facturacion.COMPROBANTE_ESTADO
    WHERE codigo = 'ENVIANDO';

    IF @estado_enviando_id IS NULL
        THROW 50042, N'El estado ENVIANDO no existe en el catálogo de comprobantes.', 1;

    UPDATE facturacion.COMPROBANTE
    SET
        comprobante_estado_id = @estado_enviando_id,
        envio_iniciado_en = SYSUTCDATETIME(),
        envio_token = @envio_token
    WHERE comprobante_id = @comprobante_id;

    COMMIT TRAN;
END
GO

CREATE OR ALTER PROCEDURE facturacion.sp_RegistrarResultadoSunat
    @comprobante_id INT,
    @nuevo_estado_codigo VARCHAR(16),
    @sunat_codigo_cdr VARCHAR(30) = NULL,
    @sunat_mensaje NVARCHAR(500) = NULL,
    @envio_token UNIQUEIDENTIFIER = NULL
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
    DECLARE @envio_token_actual UNIQUEIDENTIFIER;

    SELECT
        @estado_actual_codigo = ce.codigo,
        @envio_token_actual = c.envio_token
    FROM facturacion.COMPROBANTE c WITH (UPDLOCK, HOLDLOCK)
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    WHERE c.comprobante_id = @comprobante_id;

    IF @estado_actual_codigo IS NULL
        THROW 50040, N'El comprobante especificado no existe.', 1;

    IF @envio_token IS NOT NULL
    BEGIN
        IF @estado_actual_codigo <> 'ENVIANDO'
           OR @envio_token_actual IS NULL
           OR @envio_token_actual <> @envio_token
            THROW 50041, N'La reserva de envío SUNAT expiró o el comprobante ya fue procesado por otra operación.', 1;
    END
    ELSE IF @estado_actual_codigo NOT IN ('PENDIENTE', 'ENVIANDO')
    BEGIN
        THROW 50041, N'Solo se puede registrar resultado SUNAT para comprobantes en estado PENDIENTE o ENVIANDO.', 1;
    END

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
        sunat_mensaje = @sunat_mensaje,
        envio_iniciado_en = NULL,
        envio_token = NULL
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
