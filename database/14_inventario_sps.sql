USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarTiposMovimiento
    @solo_manuales BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        tipo_movimiento_id,
        codigo,
        nombre,
        signo
    FROM inventario.TIPO_MOVIMIENTO
    WHERE @solo_manuales = 0
       OR codigo IN ('INGRESO_INICIAL', 'INGRESO_COMPRA', 'AJUSTE_POSITIVO', 'AJUSTE_NEGATIVO')
    ORDER BY tipo_movimiento_id ASC;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarStockPorTienda
    @tienda_id INT,
    @busqueda NVARCHAR(120) = NULL,
    @categoria_id INT = NULL,
    @estado_stock VARCHAR(16) = NULL,
    @pagina INT = 1,
    @tamano_pagina INT = 25
AS
BEGIN
    SET NOCOUNT ON;

    SET @busqueda = NULLIF(TRIM(@busqueda), N'');
    SET @estado_stock = UPPER(NULLIF(TRIM(@estado_stock), ''));

    IF @pagina IS NULL OR @pagina < 1 SET @pagina = 1;
    IF @tamano_pagina IS NULL OR @tamano_pagina < 1 SET @tamano_pagina = 25;
    IF @tamano_pagina > 100 SET @tamano_pagina = 100;

    DECLARE @patron_codigo VARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN '%' + CAST(@busqueda AS VARCHAR(120)) + '%' END;
    DECLARE @patron_texto NVARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN N'%' + @busqueda + N'%' END;

    DECLARE @total_registros INT = 0;
    DECLARE @total_agotados INT = 0;
    DECLARE @total_bajo_minimo INT = 0;

    SELECT
        @total_registros = COUNT(1),
        @total_agotados = ISNULL(SUM(CASE WHEN ISNULL(s.stock_actual, 0) <= 0 THEN 1 ELSE 0 END), 0),
        @total_bajo_minimo = ISNULL(SUM(CASE WHEN ISNULL(s.stock_actual, 0) > 0 AND ISNULL(s.stock_actual, 0) <= ISNULL(s.stock_minimo, 5) THEN 1 ELSE 0 END), 0)
    FROM inventario.PRODUCTO p
    INNER JOIN ventas.TIENDA t ON t.tienda_id = @tienda_id
    LEFT JOIN inventario.STOCK_TIENDA s ON s.producto_id = p.producto_id AND s.tienda_id = t.tienda_id
    WHERE p.activo = 1
      AND p.controla_stock = 1
      AND (@categoria_id IS NULL OR p.categoria_id = @categoria_id)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR p.marca LIKE @patron_texto
      )
      AND (
          @estado_stock IS NULL
          OR (@estado_stock = 'AGOTADO' AND ISNULL(s.stock_actual, 0) <= 0)
          OR (@estado_stock = 'BAJO' AND ISNULL(s.stock_actual, 0) > 0 AND ISNULL(s.stock_actual, 0) <= ISNULL(s.stock_minimo, 5))
          OR (@estado_stock = 'DISPONIBLE' AND ISNULL(s.stock_actual, 0) > ISNULL(s.stock_minimo, 5))
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        t.tienda_id,
        t.codigo AS tienda_codigo,
        t.nombre AS tienda_nombre,
        p.producto_id,
        p.sku,
        p.codigo_barras,
        p.nombre,
        p.marca,
        p.categoria_id,
        c.nombre AS categoria_nombre,
        p.unidad_medida,
        p.precio_venta,
        ISNULL(s.stock_actual, CAST(0 AS DECIMAL(12,3))) AS stock_actual,
        ISNULL(s.stock_minimo, CAST(5 AS DECIMAL(12,3))) AS stock_minimo,
        s.actualizado_en
    FROM inventario.PRODUCTO p
    INNER JOIN ventas.TIENDA t ON t.tienda_id = @tienda_id
    LEFT JOIN inventario.CATEGORIA c ON p.categoria_id = c.categoria_id
    LEFT JOIN inventario.STOCK_TIENDA s ON s.producto_id = p.producto_id AND s.tienda_id = t.tienda_id
    WHERE p.activo = 1
      AND p.controla_stock = 1
      AND (@categoria_id IS NULL OR p.categoria_id = @categoria_id)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR p.marca LIKE @patron_texto
      )
      AND (
          @estado_stock IS NULL
          OR (@estado_stock = 'AGOTADO' AND ISNULL(s.stock_actual, 0) <= 0)
          OR (@estado_stock = 'BAJO' AND ISNULL(s.stock_actual, 0) > 0 AND ISNULL(s.stock_actual, 0) <= ISNULL(s.stock_minimo, 5))
          OR (@estado_stock = 'DISPONIBLE' AND ISNULL(s.stock_actual, 0) > ISNULL(s.stock_minimo, 5))
      )
    ORDER BY
        CASE
            WHEN ISNULL(s.stock_actual, 0) <= 0 THEN 0
            WHEN ISNULL(s.stock_actual, 0) <= ISNULL(s.stock_minimo, 5) THEN 1
            ELSE 2
        END ASC,
        p.nombre ASC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina,
        @total_agotados AS total_agotados,
        @total_bajo_minimo AS total_bajo_minimo;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_RegistrarMovimientoStock
    @tienda_id INT,
    @producto_id INT,
    @tipo_movimiento_id TINYINT,
    @cantidad DECIMAL(12,3),
    @referencia VARCHAR(60) = NULL,
    @observacion NVARCHAR(200) = NULL,
    @usuario_id INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @referencia = UPPER(NULLIF(TRIM(@referencia), ''));
    SET @observacion = NULLIF(TRIM(@observacion), N'');

    IF @cantidad IS NULL OR @cantidad <= 0
        THROW 50030, 'La cantidad del movimiento debe ser mayor a cero.', 1;

    IF NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE tienda_id = @tienda_id AND activo = 1)
        THROW 50031, 'La tienda seleccionada no existe o se encuentra inactiva.', 1;

    IF NOT EXISTS (SELECT 1 FROM inventario.PRODUCTO WHERE producto_id = @producto_id AND controla_stock = 1)
        THROW 50032, 'El producto no existe o no controla stock en inventario.', 1;

    DECLARE @signo SMALLINT;
    SELECT @signo = signo
    FROM inventario.TIPO_MOVIMIENTO
    WHERE tipo_movimiento_id = @tipo_movimiento_id
      AND codigo IN ('INGRESO_INICIAL', 'INGRESO_COMPRA', 'AJUSTE_POSITIVO', 'AJUSTE_NEGATIVO');

    IF @signo IS NULL
        THROW 50033, 'El tipo de movimiento seleccionado no es válido para registro manual.', 1;

    BEGIN TRAN;

    DECLARE @stock_tienda_id INT;
    DECLARE @stock_anterior DECIMAL(12,3) = 0;

    SELECT
        @stock_tienda_id = stock_tienda_id,
        @stock_anterior = stock_actual
    FROM inventario.STOCK_TIENDA WITH (UPDLOCK, HOLDLOCK)
    WHERE tienda_id = @tienda_id
      AND producto_id = @producto_id;

    DECLARE @delta DECIMAL(12,3) = @cantidad * @signo;
    DECLARE @stock_posterior DECIMAL(12,3) = @stock_anterior + @delta;

    IF @stock_posterior < 0
        THROW 50028, 'Stock insuficiente en la tienda para registrar la salida o ajuste negativo.', 1;

    IF @stock_tienda_id IS NULL
    BEGIN
        INSERT INTO inventario.STOCK_TIENDA (tienda_id, producto_id, stock_actual, stock_minimo, actualizado_en)
        VALUES (@tienda_id, @producto_id, @stock_posterior, 5, SYSUTCDATETIME());
    END
    ELSE
    BEGIN
        UPDATE inventario.STOCK_TIENDA
        SET stock_actual = @stock_posterior,
            actualizado_en = SYSUTCDATETIME()
        WHERE stock_tienda_id = @stock_tienda_id;
    END

    INSERT INTO inventario.MOVIMIENTO_STOCK (
        tienda_id,
        producto_id,
        tipo_movimiento_id,
        cantidad_delta,
        stock_anterior,
        stock_posterior,
        pedido_id,
        referencia,
        observacion,
        usuario_id
    )
    VALUES (
        @tienda_id,
        @producto_id,
        @tipo_movimiento_id,
        @delta,
        @stock_anterior,
        @stock_posterior,
        NULL,
        @referencia,
        @observacion,
        @usuario_id
    );

    DECLARE @movimiento_id INT = CAST(SCOPE_IDENTITY() AS INT);

    COMMIT TRAN;

    SELECT @movimiento_id AS movimiento_stock_id;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ActualizarStockMinimo
    @tienda_id INT,
    @producto_id INT,
    @stock_minimo DECIMAL(12,3)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @stock_minimo IS NULL OR @stock_minimo < 0
        THROW 50034, 'El stock mínimo no puede ser negativo.', 1;

    IF NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE tienda_id = @tienda_id)
        THROW 50031, 'La tienda seleccionada no existe.', 1;

    IF NOT EXISTS (SELECT 1 FROM inventario.PRODUCTO WHERE producto_id = @producto_id AND controla_stock = 1)
        THROW 50032, 'El producto no existe o no controla stock en inventario.', 1;

    BEGIN TRAN;

    DECLARE @stock_tienda_id INT = (
        SELECT stock_tienda_id
        FROM inventario.STOCK_TIENDA WITH (UPDLOCK, HOLDLOCK)
        WHERE tienda_id = @tienda_id
          AND producto_id = @producto_id
    );

    IF @stock_tienda_id IS NULL
    BEGIN
        INSERT INTO inventario.STOCK_TIENDA (tienda_id, producto_id, stock_actual, stock_minimo, actualizado_en)
        VALUES (@tienda_id, @producto_id, 0, @stock_minimo, SYSUTCDATETIME());
    END
    ELSE
    BEGIN
        UPDATE inventario.STOCK_TIENDA
        SET stock_minimo = @stock_minimo,
            actualizado_en = SYSUTCDATETIME()
        WHERE stock_tienda_id = @stock_tienda_id;
    END

    COMMIT TRAN;

    SELECT CAST(1 AS BIT);
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarKardex
    @tienda_id INT = NULL,
    @producto_id INT = NULL,
    @tipo_movimiento_id TINYINT = NULL,
    @busqueda NVARCHAR(120) = NULL,
    @fecha_desde DATE = NULL,
    @fecha_hasta DATE = NULL,
    @pagina INT = 1,
    @tamano_pagina INT = 25
AS
BEGIN
    SET NOCOUNT ON;

    SET @busqueda = NULLIF(TRIM(@busqueda), N'');

    IF @pagina IS NULL OR @pagina < 1 SET @pagina = 1;
    IF @tamano_pagina IS NULL OR @tamano_pagina < 1 SET @tamano_pagina = 25;
    IF @tamano_pagina > 100 SET @tamano_pagina = 100;

    DECLARE @patron_codigo VARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN '%' + CAST(@busqueda AS VARCHAR(120)) + '%' END;
    DECLARE @patron_texto NVARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN N'%' + @busqueda + N'%' END;
    DECLARE @desde_utc DATETIME2 = CASE WHEN @fecha_desde IS NOT NULL THEN DATEADD(HOUR, 5, CAST(@fecha_desde AS DATETIME2)) END;
    DECLARE @hasta_utc DATETIME2 = CASE WHEN @fecha_hasta IS NOT NULL THEN DATEADD(HOUR, 5, DATEADD(DAY, 1, CAST(@fecha_hasta AS DATETIME2))) END;

    DECLARE @total_registros INT = 0;

    SELECT @total_registros = COUNT(1)
    FROM inventario.MOVIMIENTO_STOCK m
    INNER JOIN inventario.PRODUCTO p ON m.producto_id = p.producto_id
    WHERE (@tienda_id IS NULL OR m.tienda_id = @tienda_id)
      AND (@producto_id IS NULL OR m.producto_id = @producto_id)
      AND (@tipo_movimiento_id IS NULL OR m.tipo_movimiento_id = @tipo_movimiento_id)
      AND (@desde_utc IS NULL OR m.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR m.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR m.referencia LIKE @patron_codigo
          OR m.observacion LIKE @patron_texto
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        m.movimiento_stock_id,
        m.registrado_en,
        t.tienda_id,
        t.codigo AS tienda_codigo,
        t.nombre AS tienda_nombre,
        p.producto_id,
        p.sku,
        p.nombre AS producto_nombre,
        p.unidad_medida,
        tm.tipo_movimiento_id,
        tm.codigo AS tipo_codigo,
        tm.nombre AS tipo_nombre,
        tm.signo,
        m.cantidad_delta,
        m.stock_anterior,
        m.stock_posterior,
        m.pedido_id,
        m.referencia,
        m.observacion,
        COALESCE(u.nombre, N'Sistema') AS usuario_nombre
    FROM inventario.MOVIMIENTO_STOCK m
    INNER JOIN ventas.TIENDA t ON m.tienda_id = t.tienda_id
    INNER JOIN inventario.PRODUCTO p ON m.producto_id = p.producto_id
    INNER JOIN inventario.TIPO_MOVIMIENTO tm ON m.tipo_movimiento_id = tm.tipo_movimiento_id
    LEFT JOIN seguridad.USUARIO u ON m.usuario_id = u.usuario_id
    WHERE (@tienda_id IS NULL OR m.tienda_id = @tienda_id)
      AND (@producto_id IS NULL OR m.producto_id = @producto_id)
      AND (@tipo_movimiento_id IS NULL OR m.tipo_movimiento_id = @tipo_movimiento_id)
      AND (@desde_utc IS NULL OR m.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR m.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR m.referencia LIKE @patron_codigo
          OR m.observacion LIKE @patron_texto
      )
    ORDER BY m.registrado_en DESC, m.movimiento_stock_id DESC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina;
END
GO
