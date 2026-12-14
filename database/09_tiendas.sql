USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE ventas.sp_ListarTiendas
    @busqueda NVARCHAR(120) = NULL,
    @solo_activos BIT = NULL,
    @pagina INT = NULL,
    @tamano_pagina INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @busqueda = NULLIF(TRIM(@busqueda), N'');

    DECLARE @patron_codigo VARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN '%' + CAST(@busqueda AS VARCHAR(120)) + '%' END;
    DECLARE @patron_texto NVARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN N'%' + @busqueda + N'%' END;

    IF @pagina IS NULL OR @tamano_pagina IS NULL
    BEGIN
        SELECT
            t.tienda_id,
            t.codigo,
            t.nombre,
            t.direccion,
            t.telefono,
            t.activo,
            sb.serie AS serie_boleta,
            sf.serie AS serie_factura,
            ISNULL(vc.total_vendedores, 0) AS total_vendedores
        FROM ventas.TIENDA t
        LEFT JOIN facturacion.SERIE_COMPROBANTE sb
            ON sb.tienda_id = t.tienda_id AND sb.tipo = 'BOLETA' AND sb.activo = 1
        LEFT JOIN facturacion.SERIE_COMPROBANTE sf
            ON sf.tienda_id = t.tienda_id AND sf.tipo = 'FACTURA' AND sf.activo = 1
        LEFT JOIN (
            SELECT tienda_id, COUNT(1) AS total_vendedores
            FROM ventas.VENDEDOR
            GROUP BY tienda_id
        ) vc ON vc.tienda_id = t.tienda_id
        WHERE (@solo_activos IS NULL OR t.activo = @solo_activos)
          AND (
              @busqueda IS NULL
              OR t.codigo LIKE @patron_codigo
              OR t.nombre LIKE @patron_texto
              OR t.direccion LIKE @patron_texto
          )
        ORDER BY t.tienda_id ASC;
        RETURN;
    END

    IF @pagina < 1 SET @pagina = 1;
    IF @tamano_pagina < 1 SET @tamano_pagina = 25;
    IF @tamano_pagina > 100 SET @tamano_pagina = 100;

    DECLARE @total_registros INT = 0;

    SELECT @total_registros = COUNT(1)
    FROM ventas.TIENDA t
    WHERE (@solo_activos IS NULL OR t.activo = @solo_activos)
      AND (
          @busqueda IS NULL
          OR t.codigo LIKE @patron_codigo
          OR t.nombre LIKE @patron_texto
          OR t.direccion LIKE @patron_texto
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        t.tienda_id,
        t.codigo,
        t.nombre,
        t.direccion,
        t.telefono,
        t.activo,
        sb.serie AS serie_boleta,
        sf.serie AS serie_factura,
        ISNULL(vc.total_vendedores, 0) AS total_vendedores
    FROM ventas.TIENDA t
    LEFT JOIN facturacion.SERIE_COMPROBANTE sb
        ON sb.tienda_id = t.tienda_id AND sb.tipo = 'BOLETA' AND sb.activo = 1
    LEFT JOIN facturacion.SERIE_COMPROBANTE sf
        ON sf.tienda_id = t.tienda_id AND sf.tipo = 'FACTURA' AND sf.activo = 1
    LEFT JOIN (
        SELECT tienda_id, COUNT(1) AS total_vendedores
        FROM ventas.VENDEDOR
        GROUP BY tienda_id
    ) vc ON vc.tienda_id = t.tienda_id
    WHERE (@solo_activos IS NULL OR t.activo = @solo_activos)
      AND (
          @busqueda IS NULL
          OR t.codigo LIKE @patron_codigo
          OR t.nombre LIKE @patron_texto
          OR t.direccion LIKE @patron_texto
      )
    ORDER BY t.tienda_id ASC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_ObtenerTiendaPorId
    @tienda_id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.tienda_id,
        t.codigo,
        t.nombre,
        t.direccion,
        t.telefono,
        t.activo,
        sb.serie AS serie_boleta,
        ISNULL(sb.ultimo_correlativo, 0) AS correlativo_boleta,
        sf.serie AS serie_factura,
        ISNULL(sf.ultimo_correlativo, 0) AS correlativo_factura,
        (SELECT COUNT(1) FROM ventas.VENDEDOR v WHERE v.tienda_id = t.tienda_id) AS total_vendedores
    FROM ventas.TIENDA t
    LEFT JOIN facturacion.SERIE_COMPROBANTE sb
        ON sb.tienda_id = t.tienda_id AND sb.tipo = 'BOLETA' AND sb.activo = 1
    LEFT JOIN facturacion.SERIE_COMPROBANTE sf
        ON sf.tienda_id = t.tienda_id AND sf.tipo = 'FACTURA' AND sf.activo = 1
    WHERE t.tienda_id = @tienda_id;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_SugerirProximasSeries
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @max_boleta INT = ISNULL((
        SELECT MAX(TRY_CAST(SUBSTRING(serie, 2, 3) AS INT))
        FROM facturacion.SERIE_COMPROBANTE
        WHERE tipo = 'BOLETA' AND serie LIKE 'B[0-9][0-9][0-9]'
    ), 0);

    DECLARE @max_factura INT = ISNULL((
        SELECT MAX(TRY_CAST(SUBSTRING(serie, 2, 3) AS INT))
        FROM facturacion.SERIE_COMPROBANTE
        WHERE tipo = 'FACTURA' AND serie LIKE 'F[0-9][0-9][0-9]'
    ), 0);

    DECLARE @siguiente_boleta INT = CASE WHEN @max_boleta < 999 THEN @max_boleta + 1 ELSE 999 END;
    DECLARE @siguiente_factura INT = CASE WHEN @max_factura < 999 THEN @max_factura + 1 ELSE 999 END;

    SELECT
        'B' + RIGHT('000' + CAST(@siguiente_boleta AS VARCHAR(3)), 3) AS serie_boleta,
        'F' + RIGHT('000' + CAST(@siguiente_factura AS VARCHAR(3)), 3) AS serie_factura;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_CrearTienda
    @codigo VARCHAR(24),
    @nombre NVARCHAR(120),
    @direccion NVARCHAR(220),
    @telefono VARCHAR(20) = NULL,
    @serie_boleta CHAR(4),
    @serie_factura CHAR(4),
    @activo BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @codigo = UPPER(TRIM(@codigo));
    SET @nombre = UPPER(TRIM(@nombre));
    SET @direccion = TRIM(@direccion);
    SET @telefono = NULLIF(TRIM(@telefono), '');
    SET @serie_boleta = UPPER(TRIM(@serie_boleta));
    SET @serie_factura = UPPER(TRIM(@serie_factura));

    IF @serie_boleta NOT LIKE 'B[0-9][0-9][0-9]'
        THROW 50002, 'La serie de boleta debe tener el formato B001.', 1;

    IF @serie_factura NOT LIKE 'F[0-9][0-9][0-9]'
        THROW 50003, 'La serie de factura debe tener el formato F001.', 1;

    BEGIN TRAN;

    INSERT INTO ventas.TIENDA (codigo, nombre, direccion, telefono, activo)
    VALUES (@codigo, @nombre, @direccion, @telefono, @activo);

    DECLARE @nueva_tienda_id INT = CAST(SCOPE_IDENTITY() AS INT);

    INSERT INTO facturacion.SERIE_COMPROBANTE (tienda_id, tipo, serie, ultimo_correlativo, activo)
    VALUES
        (@nueva_tienda_id, 'BOLETA', @serie_boleta, 0, 1),
        (@nueva_tienda_id, 'FACTURA', @serie_factura, 0, 1);

    COMMIT TRAN;

    SELECT @nueva_tienda_id AS tienda_id;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_ActualizarTienda
    @tienda_id INT,
    @codigo VARCHAR(24),
    @nombre NVARCHAR(120),
    @direccion NVARCHAR(220),
    @telefono VARCHAR(20) = NULL,
    @activo BIT
AS
BEGIN
    SET NOCOUNT ON;

    SET @codigo = UPPER(TRIM(@codigo));
    SET @nombre = UPPER(TRIM(@nombre));
    SET @direccion = TRIM(@direccion);
    SET @telefono = NULLIF(TRIM(@telefono), '');

    IF NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE tienda_id = @tienda_id)
    BEGIN
        SELECT CAST(0 AS INT) AS resultado;
        RETURN;
    END

    IF @activo = 0
       AND NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE activo = 1 AND tienda_id <> @tienda_id)
    BEGIN
        SELECT CAST(-1 AS INT) AS resultado;
        RETURN;
    END

    UPDATE ventas.TIENDA
    SET codigo = @codigo,
        nombre = @nombre,
        direccion = @direccion,
        telefono = @telefono,
        activo = @activo
    WHERE tienda_id = @tienda_id;

    SELECT CAST(1 AS INT) AS resultado;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_CambiarEstadoTienda
    @tienda_id INT,
    @activo BIT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE tienda_id = @tienda_id)
    BEGIN
        SELECT CAST(0 AS INT) AS resultado;
        RETURN;
    END

    IF @activo = 0
       AND NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE activo = 1 AND tienda_id <> @tienda_id)
    BEGIN
        SELECT CAST(-1 AS INT) AS resultado;
        RETURN;
    END

    UPDATE ventas.TIENDA
    SET activo = @activo
    WHERE tienda_id = @tienda_id;

    SELECT CAST(1 AS INT) AS resultado;
END
GO
