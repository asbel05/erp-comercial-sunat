USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE ventas.sp_ObtenerContextoPos
    @tienda_id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        tienda_id,
        codigo,
        nombre,
        direccion,
        telefono,
        activo
    FROM ventas.TIENDA
    WHERE tienda_id = @tienda_id;

    SELECT
        serie_comprobante_id,
        tipo,
        serie,
        ultimo_correlativo
    FROM facturacion.SERIE_COMPROBANTE
    WHERE tienda_id = @tienda_id
      AND activo = 1
    ORDER BY tipo ASC;

    SELECT
        medio_pago_id,
        codigo,
        nombre
    FROM ventas.MEDIO_PAGO
    WHERE activo = 1
    ORDER BY medio_pago_id ASC;

    SELECT
        transportista_id,
        ruc,
        razon_social
    FROM despacho.TRANSPORTISTA
    WHERE activo = 1
    ORDER BY razon_social ASC;

    SELECT TOP 1
        cliente_id,
        tipo_documento,
        numero_documento,
        nombre
    FROM ventas.CLIENTE
    WHERE tipo_documento = '0'
      AND numero_documento = '00000000';
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_BuscarProductosPos
    @tienda_id INT,
    @termino NVARCHAR(120) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @termino = NULLIF(TRIM(@termino), N'');

    IF @termino IS NULL OR LEN(@termino) < 3
    BEGIN
        SELECT TOP 0
            p.producto_id,
            p.sku,
            p.codigo_barras,
            p.nombre,
            p.marca,
            p.unidad_medida,
            p.tipo_afectacion_igv,
            p.precio_venta,
            p.controla_stock,
            CAST(NULL AS DECIMAL(12,3)) AS stock_disponible
        FROM inventario.PRODUCTO p;
        RETURN;
    END

    DECLARE @patron_codigo VARCHAR(122) = '%' + CAST(@termino AS VARCHAR(120)) + '%';
    DECLARE @patron_texto NVARCHAR(122) = N'%' + @termino + N'%';
    DECLARE @termino_upper VARCHAR(120) = UPPER(CAST(@termino AS VARCHAR(120)));

    SELECT TOP 30
        p.producto_id,
        p.sku,
        p.codigo_barras,
        p.nombre,
        p.marca,
        p.unidad_medida,
        p.tipo_afectacion_igv,
        p.precio_venta,
        p.controla_stock,
        CASE
            WHEN p.controla_stock = 1 THEN ISNULL(s.stock_actual, CAST(0 AS DECIMAL(12,3)))
            ELSE NULL
        END AS stock_disponible
    FROM inventario.PRODUCTO p
    LEFT JOIN inventario.STOCK_TIENDA s
        ON s.producto_id = p.producto_id
       AND s.tienda_id = @tienda_id
    WHERE p.activo = 1
      AND (
          p.sku LIKE @patron_codigo
          OR p.codigo_barras LIKE @patron_codigo
          OR p.nombre LIKE @patron_texto
          OR p.marca LIKE @patron_texto
      )
    ORDER BY
        CASE
            WHEN p.codigo_barras = @termino_upper OR p.sku = @termino_upper THEN 0
            WHEN p.controla_stock = 0 OR ISNULL(s.stock_actual, 0) > 0 THEN 1
            ELSE 2
        END ASC,
        p.nombre ASC;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_ObtenerVentaPorId
    @pedido_id INT,
    @es_duplicado BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @total_recibido_bd DECIMAL(12,2) = (
        SELECT ISNULL(SUM(monto_entregado), 0)
        FROM ventas.PAGO
        WHERE pedido_id = @pedido_id
    );

    SELECT
        p.pedido_id,
        p.operacion_id,
        p.registrado_en,
        p.moneda,
        p.subtotal,
        p.igv,
        p.total,
        CASE WHEN @total_recibido_bd > 0 THEN @total_recibido_bd ELSE p.total END AS total_recibido,
        CASE WHEN @total_recibido_bd > p.total THEN @total_recibido_bd - p.total ELSE CAST(0 AS DECIMAL(12,2)) END AS vuelto,
        @es_duplicado AS es_duplicado,
        pe.codigo AS pedido_estado_codigo,
        pe.nombre AS pedido_estado_nombre,
        c.comprobante_id,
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
        t.tienda_id,
        t.codigo AS tienda_codigo,
        t.nombre AS tienda_nombre,
        t.direccion AS tienda_direccion,
        t.telefono AS tienda_telefono,
        v.vendedor_id,
        v.codigo_vendedor,
        u.nombre AS vendedor_nombre,
        e.envio_id,
        e.punto_partida,
        e.punto_llegada,
        e.fecha_programada,
        e.modalidad,
        ee.codigo AS envio_estado_codigo,
        tr.razon_social AS transportista_razon_social
    FROM ventas.PEDIDO p
    INNER JOIN ventas.PEDIDO_ESTADO pe ON p.pedido_estado_id = pe.pedido_estado_id
    INNER JOIN ventas.TIENDA t ON p.tienda_id = t.tienda_id
    INNER JOIN ventas.VENDEDOR v ON p.vendedor_id = v.vendedor_id
    INNER JOIN seguridad.USUARIO u ON v.usuario_id = u.usuario_id
    INNER JOIN facturacion.COMPROBANTE c ON c.pedido_id = p.pedido_id
    INNER JOIN facturacion.SERIE_COMPROBANTE sc ON c.serie_comprobante_id = sc.serie_comprobante_id
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    LEFT JOIN despacho.ENVIO e ON e.pedido_id = p.pedido_id
    LEFT JOIN despacho.ENVIO_ESTADO ee ON e.envio_estado_id = ee.envio_estado_id
    LEFT JOIN despacho.TRANSPORTISTA tr ON e.transportista_id = tr.transportista_id
    WHERE p.pedido_id = @pedido_id;

    SELECT
        pd.pedido_detalle_id,
        pd.producto_id,
        pr.sku,
        pd.descripcion,
        pd.unidad_medida,
        pd.tipo_afectacion_igv,
        pd.cantidad,
        pd.precio_unitario,
        CAST(ROUND(pd.cantidad * pd.precio_unitario, 2) AS DECIMAL(12,2)) AS importe
    FROM ventas.PEDIDO_DETALLE pd
    INNER JOIN inventario.PRODUCTO pr ON pd.producto_id = pr.producto_id
    WHERE pd.pedido_id = @pedido_id
    ORDER BY pd.pedido_detalle_id ASC;

    SELECT
        pg.pago_id,
        pg.medio_pago_id,
        mp.codigo AS medio_codigo,
        mp.nombre AS medio_nombre,
        pg.monto,
        pg.monto_entregado,
        pg.referencia
    FROM ventas.PAGO pg
    INNER JOIN ventas.MEDIO_PAGO mp ON pg.medio_pago_id = mp.medio_pago_id
    WHERE pg.pedido_id = @pedido_id
    ORDER BY pg.pago_id ASC;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_RegistrarVenta
    @operacion_id UNIQUEIDENTIFIER,
    @tienda_id INT,
    @vendedor_id INT,
    @cliente_id INT,
    @tipo_comprobante VARCHAR(8),
    @detalles ventas.TVP_PedidoDetalle READONLY,
    @pagos ventas.TVP_Pago READONLY,
    @con_envio BIT = 0,
    @punto_llegada NVARCHAR(220) = NULL,
    @modalidad VARCHAR(12) = NULL,
    @transportista_id INT = NULL,
    @fecha_programada DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @tipo_comprobante = UPPER(TRIM(@tipo_comprobante));
    SET @punto_llegada = NULLIF(TRIM(@punto_llegada), N'');
    SET @modalidad = UPPER(NULLIF(TRIM(@modalidad), ''));

    IF @operacion_id IS NULL
        THROW 50010, 'La operación requiere una clave de idempotencia válida.', 1;

    IF @tipo_comprobante NOT IN ('BOLETA', 'FACTURA')
        THROW 50010, 'El tipo de comprobante debe ser BOLETA o FACTURA.', 1;

    BEGIN TRAN;

    DECLARE @pedido_existente_id INT;
    SELECT @pedido_existente_id = pedido_id
    FROM ventas.PEDIDO WITH (UPDLOCK, HOLDLOCK)
    WHERE operacion_id = @operacion_id;

    IF @pedido_existente_id IS NOT NULL
    BEGIN
        COMMIT TRAN;
        EXEC ventas.sp_ObtenerVentaPorId
            @pedido_id = @pedido_existente_id,
            @es_duplicado = 1;
        RETURN;
    END

    DECLARE @tienda_direccion NVARCHAR(220);
    SELECT @tienda_direccion = direccion
    FROM ventas.TIENDA
    WHERE tienda_id = @tienda_id
      AND activo = 1;

    IF @tienda_direccion IS NULL
        THROW 50011, 'La tienda asignada no existe o se encuentra inactiva.', 1;

    DECLARE @vendedor_usuario_id INT;
    SELECT @vendedor_usuario_id = v.usuario_id
    FROM ventas.VENDEDOR v
    INNER JOIN seguridad.USUARIO u ON v.usuario_id = u.usuario_id
    WHERE v.vendedor_id = @vendedor_id
      AND v.tienda_id = @tienda_id
      AND u.activo = 1;

    IF @vendedor_usuario_id IS NULL
        THROW 50012, 'El vendedor no está activo o no pertenece a la tienda seleccionada.', 1;

    IF NOT EXISTS (SELECT 1 FROM @detalles)
        THROW 50013, 'El pedido debe contener al menos un producto.', 1;

    IF EXISTS (SELECT 1 FROM @detalles WHERE cantidad <= 0)
        THROW 50013, 'Todas las cantidades del pedido deben ser mayores a cero.', 1;

    DECLARE @lineas TABLE (
        producto_id INT NOT NULL PRIMARY KEY,
        descripcion NVARCHAR(160) NOT NULL,
        unidad_medida VARCHAR(5) NOT NULL,
        tipo_afectacion_igv CHAR(2) NOT NULL,
        controla_stock BIT NOT NULL,
        cantidad DECIMAL(12,3) NOT NULL,
        precio_unitario DECIMAL(12,2) NOT NULL,
        importe DECIMAL(12,2) NOT NULL
    );

    INSERT INTO @lineas (producto_id, descripcion, unidad_medida, tipo_afectacion_igv, controla_stock, cantidad, precio_unitario, importe)
    SELECT
        d.producto_id,
        p.nombre,
        p.unidad_medida,
        p.tipo_afectacion_igv,
        p.controla_stock,
        SUM(d.cantidad) AS cantidad,
        p.precio_venta,
        CAST(ROUND(SUM(d.cantidad) * p.precio_venta, 2) AS DECIMAL(12,2)) AS importe
    FROM @detalles d
    INNER JOIN inventario.PRODUCTO p ON d.producto_id = p.producto_id
    WHERE p.activo = 1
    GROUP BY d.producto_id, p.nombre, p.unidad_medida, p.tipo_afectacion_igv, p.controla_stock, p.precio_venta;

    DECLARE @productos_distintos_enviados INT = (SELECT COUNT(DISTINCT producto_id) FROM @detalles);
    DECLARE @productos_validos INT = (SELECT COUNT(1) FROM @lineas);

    IF @productos_validos <> @productos_distintos_enviados OR @productos_validos = 0
        THROW 50014, 'Uno o más productos del pedido no existen o están inactivos.', 1;

    DECLARE @stock_bloqueado TABLE (
        stock_tienda_id INT NOT NULL,
        producto_id INT NOT NULL PRIMARY KEY,
        cantidad DECIMAL(12,3) NOT NULL,
        stock_anterior DECIMAL(12,3) NOT NULL,
        stock_posterior DECIMAL(12,3) NOT NULL
    );

    DECLARE @lineas_con_stock INT = (SELECT COUNT(1) FROM @lineas WHERE controla_stock = 1);

    IF @lineas_con_stock > 0
    BEGIN
        INSERT INTO @stock_bloqueado (stock_tienda_id, producto_id, cantidad, stock_anterior, stock_posterior)
        SELECT
            s.stock_tienda_id,
            l.producto_id,
            l.cantidad,
            s.stock_actual,
            s.stock_actual - l.cantidad
        FROM @lineas l
        INNER JOIN inventario.STOCK_TIENDA s WITH (UPDLOCK, HOLDLOCK)
            ON s.tienda_id = @tienda_id
           AND s.producto_id = l.producto_id
        WHERE l.controla_stock = 1
          AND s.stock_actual >= l.cantidad;

        IF (SELECT COUNT(1) FROM @stock_bloqueado) <> @lineas_con_stock
            THROW 50027, 'Stock insuficiente en la tienda para uno o más productos del pedido.', 1;
    END

    DECLARE @total DECIMAL(12,2) = (SELECT SUM(importe) FROM @lineas);
    DECLARE @total_gravado_con_igv DECIMAL(12,2) = ISNULL((SELECT SUM(importe) FROM @lineas WHERE tipo_afectacion_igv = '10'), 0);
    DECLARE @total_no_gravado DECIMAL(12,2) = ISNULL((SELECT SUM(importe) FROM @lineas WHERE tipo_afectacion_igv <> '10'), 0);
    DECLARE @base_gravada DECIMAL(12,2) = CAST(ROUND(@total_gravado_con_igv / 1.18, 2) AS DECIMAL(12,2));
    DECLARE @igv DECIMAL(12,2) = @total_gravado_con_igv - @base_gravada;
    DECLARE @subtotal DECIMAL(12,2) = @base_gravada + @total_no_gravado;

    IF @total IS NULL OR @total <= 0
        THROW 50013, 'El total del pedido debe ser mayor a cero.', 1;

    DECLARE @receptor_tipo_doc CHAR(1);
    DECLARE @receptor_numero_doc VARCHAR(12);
    DECLARE @receptor_nombre NVARCHAR(160);

    SELECT
        @receptor_tipo_doc = tipo_documento,
        @receptor_numero_doc = numero_documento,
        @receptor_nombre = nombre
    FROM ventas.CLIENTE
    WHERE cliente_id = @cliente_id;

    IF @receptor_tipo_doc IS NULL
        THROW 50015, 'El cliente seleccionado no existe.', 1;

    IF @tipo_comprobante = 'FACTURA' AND @receptor_tipo_doc <> '6'
        THROW 50016, 'La factura requiere un cliente con RUC.', 1;

    IF @tipo_comprobante = 'BOLETA' AND @receptor_tipo_doc = '0' AND @total > 700.00
        THROW 50017, 'Una boleta mayor a S/ 700.00 requiere identificar al cliente.', 1;

    IF NOT EXISTS (SELECT 1 FROM @pagos)
        THROW 50018, 'Debes registrar al menos un pago para finalizar la venta.', 1;

    IF EXISTS (SELECT 1 FROM @pagos WHERE monto <= 0)
        THROW 50018, 'Todos los montos de pago deben ser mayores a cero.', 1;

    DECLARE @pagos_validados TABLE (
        medio_pago_id TINYINT NOT NULL,
        codigo VARCHAR(24) NOT NULL,
        monto DECIMAL(12,2) NOT NULL,
        referencia VARCHAR(100) NULL
    );

    INSERT INTO @pagos_validados (medio_pago_id, codigo, monto, referencia)
    SELECT
        pg.medio_pago_id,
        mp.codigo,
        pg.monto,
        NULLIF(TRIM(pg.referencia), '')
    FROM @pagos pg
    INNER JOIN ventas.MEDIO_PAGO mp ON pg.medio_pago_id = mp.medio_pago_id
    WHERE mp.activo = 1;

    IF (SELECT COUNT(1) FROM @pagos_validados) <> (SELECT COUNT(1) FROM @pagos)
        THROW 50019, 'Uno o más medios de pago no existen o están inactivos.', 1;

    IF EXISTS (SELECT 1 FROM @pagos_validados WHERE codigo <> 'EFECTIVO' AND referencia IS NULL)
        THROW 50020, 'Los pagos digitales requieren número de operación.', 1;

    DECLARE @total_digital DECIMAL(12,2) = ISNULL((SELECT SUM(monto) FROM @pagos_validados WHERE codigo <> 'EFECTIVO'), 0);
    DECLARE @total_efectivo DECIMAL(12,2) = ISNULL((SELECT SUM(monto) FROM @pagos_validados WHERE codigo = 'EFECTIVO'), 0);
    DECLARE @total_recibido DECIMAL(12,2) = @total_digital + @total_efectivo;

    IF @total_digital > @total
        THROW 50021, 'Los pagos digitales no pueden superar el total del pedido.', 1;

    IF @total_digital = @total AND @total_efectivo > 0
        THROW 50021, 'El pedido ya está cubierto por los pagos digitales; quita el pago en efectivo.', 1;

    IF @total_recibido < @total
        THROW 50022, 'El monto pagado es insuficiente para cubrir el total del pedido.', 1;

    DECLARE @efectivo_neto DECIMAL(12,2) = @total - @total_digital;

    IF @con_envio = 1
    BEGIN
        IF @punto_llegada IS NULL
            THROW 50023, 'La dirección de entrega es obligatoria para registrar un envío.', 1;

        IF @modalidad NOT IN ('PRIVADO', 'PUBLICO')
            THROW 50024, 'La modalidad de envío debe ser PRIVADO o PUBLICO.', 1;

        IF @modalidad = 'PRIVADO'
        BEGIN
            SET @transportista_id = NULL;
        END
        ELSE
        BEGIN
            IF @transportista_id IS NULL
               OR NOT EXISTS (SELECT 1 FROM despacho.TRANSPORTISTA WHERE transportista_id = @transportista_id AND activo = 1)
                THROW 50025, 'Selecciona un transportista activo para envío público.', 1;
        END
    END

    DECLARE @serie_comprobante_id INT;
    DECLARE @nuevo_correlativo INT;

    SELECT
        @serie_comprobante_id = serie_comprobante_id,
        @nuevo_correlativo = ultimo_correlativo + 1
    FROM facturacion.SERIE_COMPROBANTE WITH (UPDLOCK, HOLDLOCK)
    WHERE tienda_id = @tienda_id
      AND tipo = @tipo_comprobante
      AND activo = 1;

    IF @serie_comprobante_id IS NULL
        THROW 50026, 'La tienda no tiene una serie activa configurada para este tipo de comprobante.', 1;

    UPDATE facturacion.SERIE_COMPROBANTE
    SET ultimo_correlativo = @nuevo_correlativo
    WHERE serie_comprobante_id = @serie_comprobante_id;

    INSERT INTO ventas.PEDIDO (
        tienda_id,
        cliente_id,
        vendedor_id,
        moneda,
        subtotal,
        igv,
        total,
        pedido_estado_id,
        operacion_id
    )
    VALUES (
        @tienda_id,
        @cliente_id,
        @vendedor_id,
        'PEN',
        @subtotal,
        @igv,
        @total,
        1,
        @operacion_id
    );

    DECLARE @nuevo_pedido_id INT = CAST(SCOPE_IDENTITY() AS INT);

    INSERT INTO ventas.PEDIDO_DETALLE (pedido_id, producto_id, descripcion, cantidad, precio_unitario, unidad_medida, tipo_afectacion_igv)
    SELECT @nuevo_pedido_id, producto_id, descripcion, cantidad, precio_unitario, unidad_medida, tipo_afectacion_igv
    FROM @lineas;

    IF EXISTS (SELECT 1 FROM @stock_bloqueado)
    BEGIN
        DECLARE @referencia_pedido VARCHAR(60) = 'PED-' + RIGHT('000000' + CAST(@nuevo_pedido_id AS VARCHAR(10)), 6);

        UPDATE s
        SET s.stock_actual = sb.stock_posterior,
            s.actualizado_en = SYSUTCDATETIME()
        FROM inventario.STOCK_TIENDA s
        INNER JOIN @stock_bloqueado sb ON s.stock_tienda_id = sb.stock_tienda_id;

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
        SELECT
            @tienda_id,
            sb.producto_id,
            3,
            -sb.cantidad,
            sb.stock_anterior,
            sb.stock_posterior,
            @nuevo_pedido_id,
            @referencia_pedido,
            N'Salida automática por venta POS',
            @vendedor_usuario_id
        FROM @stock_bloqueado sb;
    END

    INSERT INTO ventas.PAGO (pedido_id, medio_pago_id, monto, monto_entregado, pago_estado_id, referencia)
    SELECT @nuevo_pedido_id, medio_pago_id, monto, monto, 2, referencia
    FROM @pagos_validados
    WHERE codigo <> 'EFECTIVO';

    IF @efectivo_neto > 0
    BEGIN
        DECLARE @medio_efectivo_id TINYINT = (
            SELECT TOP 1 medio_pago_id
            FROM @pagos_validados
            WHERE codigo = 'EFECTIVO'
        );

        INSERT INTO ventas.PAGO (pedido_id, medio_pago_id, monto, monto_entregado, pago_estado_id, referencia)
        VALUES (@nuevo_pedido_id, @medio_efectivo_id, @efectivo_neto, @total_efectivo, 2, NULL);
    END

    INSERT INTO facturacion.COMPROBANTE (
        pedido_id,
        serie_comprobante_id,
        correlativo,
        receptor_tipo_doc,
        receptor_numero_doc,
        receptor_nombre,
        emitido_en,
        comprobante_estado_id
    )
    VALUES (
        @nuevo_pedido_id,
        @serie_comprobante_id,
        @nuevo_correlativo,
        @receptor_tipo_doc,
        @receptor_numero_doc,
        @receptor_nombre,
        NULL,
        1
    );

    IF @con_envio = 1
    BEGIN
        INSERT INTO despacho.ENVIO (
            pedido_id,
            punto_partida,
            punto_llegada,
            fecha_programada,
            modalidad,
            envio_estado_id,
            transportista_id
        )
        VALUES (
            @nuevo_pedido_id,
            @tienda_direccion,
            @punto_llegada,
            @fecha_programada,
            @modalidad,
            1,
            @transportista_id
        );
    END

    COMMIT TRAN;

    EXEC ventas.sp_ObtenerVentaPorId
        @pedido_id = @nuevo_pedido_id,
        @es_duplicado = 0;
END
GO

CREATE OR ALTER PROCEDURE ventas.sp_ListarVentas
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
    DECLARE @total_confirmado DECIMAL(14,2) = 0;

    SELECT
        @total_registros = COUNT(1),
        @total_confirmado = ISNULL(SUM(CASE WHEN pe.codigo = 'CONFIRMADO' THEN p.total ELSE CAST(0 AS DECIMAL(12,2)) END), 0)
    FROM ventas.PEDIDO p
    INNER JOIN ventas.PEDIDO_ESTADO pe ON p.pedido_estado_id = pe.pedido_estado_id
    INNER JOIN ventas.VENDEDOR v ON p.vendedor_id = v.vendedor_id
    INNER JOIN seguridad.USUARIO u ON v.usuario_id = u.usuario_id
    INNER JOIN facturacion.COMPROBANTE c ON c.pedido_id = p.pedido_id
    INNER JOIN facturacion.SERIE_COMPROBANTE sc ON c.serie_comprobante_id = sc.serie_comprobante_id
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    WHERE (@tienda_id IS NULL OR p.tienda_id = @tienda_id)
      AND (@tipo_comprobante IS NULL OR sc.tipo = @tipo_comprobante)
      AND (@comprobante_estado_codigo IS NULL OR ce.codigo = @comprobante_estado_codigo)
      AND (@desde_utc IS NULL OR p.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR p.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR ('PED-' + RIGHT('000000' + CAST(p.pedido_id AS VARCHAR(10)), 6)) LIKE @patron_codigo
          OR (sc.serie + '-' + RIGHT('00000000' + CAST(c.correlativo AS VARCHAR(10)), 8)) LIKE @patron_codigo
          OR (sc.serie + '-' + CAST(c.correlativo AS VARCHAR(10))) LIKE @patron_codigo
          OR c.receptor_numero_doc LIKE @patron_codigo
          OR c.receptor_nombre LIKE @patron_texto
          OR u.nombre LIKE @patron_texto
          OR v.codigo_vendedor LIKE @patron_codigo
      );

    DECLARE @total_paginas INT = CASE WHEN @total_registros = 0 THEN 1 ELSE ((@total_registros - 1) / @tamano_pagina) + 1 END;
    IF @pagina > @total_paginas SET @pagina = @total_paginas;

    DECLARE @offset INT = (@pagina - 1) * @tamano_pagina;

    SELECT
        p.pedido_id,
        p.registrado_en,
        p.moneda,
        p.subtotal,
        p.igv,
        p.total,
        pe.codigo AS pedido_estado_codigo,
        pe.nombre AS pedido_estado_nombre,
        c.comprobante_id,
        sc.tipo AS tipo_comprobante,
        sc.serie,
        c.correlativo,
        ce.codigo AS comprobante_estado_codigo,
        ce.nombre AS comprobante_estado_nombre,
        c.receptor_tipo_doc,
        c.receptor_numero_doc,
        c.receptor_nombre,
        t.tienda_id,
        t.codigo AS tienda_codigo,
        t.nombre AS tienda_nombre,
        v.codigo_vendedor,
        u.nombre AS vendedor_nombre,
        ISNULL(pg.medios_pago_resumen, N'') AS medios_pago_resumen,
        CAST(CASE WHEN e.envio_id IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS tiene_envio,
        e.modalidad AS envio_modalidad,
        ee.codigo AS envio_estado_codigo
    FROM ventas.PEDIDO p
    INNER JOIN ventas.PEDIDO_ESTADO pe ON p.pedido_estado_id = pe.pedido_estado_id
    INNER JOIN ventas.TIENDA t ON p.tienda_id = t.tienda_id
    INNER JOIN ventas.VENDEDOR v ON p.vendedor_id = v.vendedor_id
    INNER JOIN seguridad.USUARIO u ON v.usuario_id = u.usuario_id
    INNER JOIN facturacion.COMPROBANTE c ON c.pedido_id = p.pedido_id
    INNER JOIN facturacion.SERIE_COMPROBANTE sc ON c.serie_comprobante_id = sc.serie_comprobante_id
    INNER JOIN facturacion.COMPROBANTE_ESTADO ce ON c.comprobante_estado_id = ce.comprobante_estado_id
    LEFT JOIN despacho.ENVIO e ON e.pedido_id = p.pedido_id
    LEFT JOIN despacho.ENVIO_ESTADO ee ON e.envio_estado_id = ee.envio_estado_id
    OUTER APPLY (
        SELECT STRING_AGG(mp.nombre, N' + ') WITHIN GROUP (ORDER BY pgi.pago_id ASC) AS medios_pago_resumen
        FROM ventas.PAGO pgi
        INNER JOIN ventas.MEDIO_PAGO mp ON pgi.medio_pago_id = mp.medio_pago_id
        WHERE pgi.pedido_id = p.pedido_id
    ) pg
    WHERE (@tienda_id IS NULL OR p.tienda_id = @tienda_id)
      AND (@tipo_comprobante IS NULL OR sc.tipo = @tipo_comprobante)
      AND (@comprobante_estado_codigo IS NULL OR ce.codigo = @comprobante_estado_codigo)
      AND (@desde_utc IS NULL OR p.registrado_en >= @desde_utc)
      AND (@hasta_utc IS NULL OR p.registrado_en < @hasta_utc)
      AND (
          @busqueda IS NULL
          OR ('PED-' + RIGHT('000000' + CAST(p.pedido_id AS VARCHAR(10)), 6)) LIKE @patron_codigo
          OR (sc.serie + '-' + RIGHT('00000000' + CAST(c.correlativo AS VARCHAR(10)), 8)) LIKE @patron_codigo
          OR (sc.serie + '-' + CAST(c.correlativo AS VARCHAR(10))) LIKE @patron_codigo
          OR c.receptor_numero_doc LIKE @patron_codigo
          OR c.receptor_nombre LIKE @patron_texto
          OR u.nombre LIKE @patron_texto
          OR v.codigo_vendedor LIKE @patron_codigo
      )
    ORDER BY p.pedido_id DESC
    OFFSET @offset ROWS FETCH NEXT @tamano_pagina ROWS ONLY;

    SELECT
        @total_registros AS total_registros,
        @pagina AS pagina_actual,
        @tamano_pagina AS tamano_pagina,
        @total_confirmado AS total_confirmado;
END
GO
