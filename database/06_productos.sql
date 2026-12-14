USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarProductos
    @busqueda NVARCHAR(120) = NULL,
    @solo_activos BIT = NULL,
    @categoria_id INT = NULL,
    @tipo_afectacion_igv CHAR(2) = NULL,
    @pagina INT = NULL,
    @tamano_pagina INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @busqueda = NULLIF(TRIM(@busqueda), N'');
    SET @tipo_afectacion_igv = NULLIF(TRIM(@tipo_afectacion_igv), '');

    DECLARE @patron_codigo VARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN '%' + CAST(@busqueda AS VARCHAR(120)) + '%' END;
    DECLARE @patron_texto NVARCHAR(122) = CASE WHEN @busqueda IS NOT NULL THEN N'%' + @busqueda + N'%' END;

    IF @pagina IS NULL OR @tamano_pagina IS NULL
    BEGIN
        SELECT
            p.producto_id,
            p.sku,
            p.nombre,
            p.precio_venta,
            p.activo,
            p.categoria_id,
            c.codigo AS categoria_codigo,
            c.nombre AS categoria_nombre,
            p.codigo_barras,
            p.marca,
            p.unidad_medida,
            p.tipo_afectacion_igv,
            p.precio_costo,
            p.controla_stock
        FROM inventario.PRODUCTO p
        LEFT JOIN inventario.CATEGORIA c ON p.categoria_id = c.categoria_id
        WHERE (@solo_activos IS NULL OR p.activo = @solo_activos)
          AND (@categoria_id IS NULL OR p.categoria_id = @categoria_id)
          AND (@tipo_afectacion_igv IS NULL OR p.tipo_afectacion_igv = @tipo_afectacion_igv)
          AND (
              @busqueda IS NULL
              OR p.sku LIKE @patron_codigo
              OR p.codigo_barras LIKE @patron_codigo
              OR p.nombre LIKE @patron_texto
              OR p.marca LIKE @patron_texto
          )
        ORDER BY p.producto_id DESC;
        RETURN;
    END

    IF @pagina < 1 SET @pagina = 1;
    IF @tamano_pagina < 1 SET @tamano_pagina = 25;
    IF @tamano_pagina > 100 SET @tamano_pagina = 100;

    DECLARE @total_registros INT = 0;
    DECLARE @total_activos INT = 0;

    SELECT
        @total_registros = COUNT(1),
        @total_activos = ISNULL(SUM(CASE WHEN p.activo = 1 THEN 1 ELSE 0 END), 0)
    FROM inventario.PRODUCTO p
    WHERE (@solo_activos IS NULL OR p.activo = @solo_activos)
      AND (@categoria_id IS NULL OR p.categoria_id = @categoria_id)
      AND (@tipo_afectacion_igv IS NULL OR p.tipo_afectacion_igv = @tipo_afectacion_igv)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR p.marca LIKE @patron_texto
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        p.producto_id,
        p.sku,
        p.nombre,
        p.precio_venta,
        p.activo,
        p.categoria_id,
        c.codigo AS categoria_codigo,
        c.nombre AS categoria_nombre,
        p.codigo_barras,
        p.marca,
        p.unidad_medida,
        p.tipo_afectacion_igv,
        p.precio_costo,
        p.controla_stock
    FROM inventario.PRODUCTO p
    LEFT JOIN inventario.CATEGORIA c ON p.categoria_id = c.categoria_id
    WHERE (@solo_activos IS NULL OR p.activo = @solo_activos)
      AND (@categoria_id IS NULL OR p.categoria_id = @categoria_id)
      AND (@tipo_afectacion_igv IS NULL OR p.tipo_afectacion_igv = @tipo_afectacion_igv)
      AND (
          @busqueda IS NULL
          OR p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR p.marca LIKE @patron_texto
      )
    ORDER BY p.producto_id DESC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina,
        @total_activos AS total_activos;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ObtenerProductoPorId
    @producto_id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        p.producto_id,
        p.sku,
        p.nombre,
        p.precio_venta,
        p.activo,
        p.categoria_id,
        c.codigo AS categoria_codigo,
        c.nombre AS categoria_nombre,
        p.codigo_barras,
        p.marca,
        p.unidad_medida,
        p.tipo_afectacion_igv,
        p.precio_costo,
        p.controla_stock
    FROM inventario.PRODUCTO p
    LEFT JOIN inventario.CATEGORIA c ON p.categoria_id = c.categoria_id
    WHERE p.producto_id = @producto_id;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_CrearProducto
    @sku VARCHAR(32),
    @nombre NVARCHAR(120),
    @precio_venta DECIMAL(12,2),
    @activo BIT = 1,
    @categoria_id INT = NULL,
    @codigo_barras VARCHAR(32) = NULL,
    @marca NVARCHAR(60) = NULL,
    @unidad_medida VARCHAR(5) = 'NIU',
    @tipo_afectacion_igv CHAR(2) = '10',
    @precio_costo DECIMAL(12,2) = NULL,
    @controla_stock BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @sku = UPPER(TRIM(@sku));
    SET @nombre = TRIM(@nombre);
    SET @codigo_barras = UPPER(NULLIF(TRIM(@codigo_barras), ''));
    SET @marca = UPPER(NULLIF(TRIM(@marca), N''));
    SET @unidad_medida = UPPER(TRIM(@unidad_medida));
    SET @tipo_afectacion_igv = TRIM(@tipo_afectacion_igv);

    IF @unidad_medida = 'ZZ'
        SET @controla_stock = 0;

    IF @categoria_id IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE categoria_id = @categoria_id AND activo = 1)
        THROW 50006, 'La categoría seleccionada no existe o se encuentra inactiva.', 1;

    INSERT INTO inventario.PRODUCTO (
        sku,
        nombre,
        precio_venta,
        activo,
        categoria_id,
        codigo_barras,
        marca,
        unidad_medida,
        tipo_afectacion_igv,
        precio_costo,
        controla_stock
    )
    VALUES (
        @sku,
        @nombre,
        @precio_venta,
        @activo,
        @categoria_id,
        @codigo_barras,
        @marca,
        @unidad_medida,
        @tipo_afectacion_igv,
        @precio_costo,
        @controla_stock
    );

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS producto_id;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ActualizarProducto
    @producto_id INT,
    @sku VARCHAR(32),
    @nombre NVARCHAR(120),
    @activo BIT,
    @categoria_id INT = NULL,
    @codigo_barras VARCHAR(32) = NULL,
    @marca NVARCHAR(60) = NULL,
    @unidad_medida VARCHAR(5) = 'NIU',
    @tipo_afectacion_igv CHAR(2) = '10',
    @controla_stock BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @sku = UPPER(TRIM(@sku));
    SET @nombre = TRIM(@nombre);
    SET @codigo_barras = UPPER(NULLIF(TRIM(@codigo_barras), ''));
    SET @marca = UPPER(NULLIF(TRIM(@marca), N''));
    SET @unidad_medida = UPPER(TRIM(@unidad_medida));
    SET @tipo_afectacion_igv = TRIM(@tipo_afectacion_igv);

    IF @unidad_medida = 'ZZ'
        SET @controla_stock = 0;

    IF @categoria_id IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE categoria_id = @categoria_id)
        THROW 50006, 'La categoría seleccionada no existe.', 1;

    UPDATE inventario.PRODUCTO
    SET sku = @sku,
        nombre = @nombre,
        activo = @activo,
        categoria_id = @categoria_id,
        codigo_barras = @codigo_barras,
        marca = @marca,
        unidad_medida = @unidad_medida,
        tipo_afectacion_igv = @tipo_afectacion_igv,
        controla_stock = @controla_stock
    WHERE producto_id = @producto_id;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT);
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ActualizarPrecioProducto
    @producto_id INT,
    @precio_venta DECIMAL(12,2),
    @precio_costo DECIMAL(12,2) = NULL,
    @usuario_id INT = NULL,
    @motivo NVARCHAR(160) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @motivo = NULLIF(TRIM(@motivo), N'');

    BEGIN TRAN;

    DECLARE @precio_anterior DECIMAL(12,2);
    DECLARE @costo_anterior DECIMAL(12,2);

    SELECT
        @precio_anterior = precio_venta,
        @costo_anterior = precio_costo
    FROM inventario.PRODUCTO WITH (UPDLOCK)
    WHERE producto_id = @producto_id;

    IF @precio_anterior IS NULL
    BEGIN
        ROLLBACK TRAN;
        SELECT CAST(0 AS BIT);
        RETURN;
    END

    UPDATE inventario.PRODUCTO
    SET precio_venta = @precio_venta,
        precio_costo = @precio_costo
    WHERE producto_id = @producto_id;

    IF @precio_anterior <> @precio_venta
       OR ISNULL(@costo_anterior, -1) <> ISNULL(@precio_costo, -1)
    BEGIN
        INSERT INTO inventario.PRODUCTO_PRECIO_HISTORIAL (
            producto_id,
            precio_anterior,
            precio_nuevo,
            costo_anterior,
            costo_nuevo,
            usuario_id,
            motivo
        )
        VALUES (
            @producto_id,
            @precio_anterior,
            @precio_venta,
            @costo_anterior,
            @precio_costo,
            @usuario_id,
            @motivo
        );
    END

    COMMIT TRAN;

    SELECT CAST(1 AS BIT);
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_CambiarEstadoProducto
    @producto_id INT,
    @activo BIT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE inventario.PRODUCTO
    SET activo = @activo
    WHERE producto_id = @producto_id;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT);
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarHistorialPreciosProducto
    @producto_id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 50
        h.historial_precio_id,
        h.producto_id,
        h.precio_anterior,
        h.precio_nuevo,
        h.costo_anterior,
        h.costo_nuevo,
        COALESCE(u.nombre, N'Sistema') AS usuario_nombre,
        h.motivo,
        h.cambiado_en
    FROM inventario.PRODUCTO_PRECIO_HISTORIAL h
    LEFT JOIN seguridad.USUARIO u ON h.usuario_id = u.usuario_id
    WHERE h.producto_id = @producto_id
    ORDER BY h.cambiado_en DESC, h.historial_precio_id DESC;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_ListarCategorias
    @solo_activas BIT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        c.categoria_id,
        c.codigo,
        c.nombre,
        c.activo,
        COUNT(p.producto_id) AS total_productos
    FROM inventario.CATEGORIA c
    LEFT JOIN inventario.PRODUCTO p ON p.categoria_id = c.categoria_id
    WHERE (@solo_activas IS NULL OR c.activo = @solo_activas)
    GROUP BY c.categoria_id, c.codigo, c.nombre, c.activo
    ORDER BY c.nombre ASC;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_CrearCategoria
    @codigo VARCHAR(24),
    @nombre NVARCHAR(80)
AS
BEGIN
    SET NOCOUNT ON;

    SET @codigo = UPPER(TRIM(@codigo));
    SET @nombre = TRIM(@nombre);

    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo)
    VALUES (@codigo, @nombre, 1);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS categoria_id;
END
GO

CREATE OR ALTER PROCEDURE inventario.sp_CambiarEstadoCategoria
    @categoria_id INT,
    @activo BIT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE inventario.CATEGORIA
    SET activo = @activo
    WHERE categoria_id = @categoria_id;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT);
END
GO
