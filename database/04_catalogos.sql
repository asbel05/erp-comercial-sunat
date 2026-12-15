USE MiniVentas;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Roles
IF NOT EXISTS (SELECT 1 FROM seguridad.ROL WHERE rol_id = 1)
    INSERT INTO seguridad.ROL (rol_id, codigo, nombre) VALUES (1, 'ADMIN', 'Administrador');

IF NOT EXISTS (SELECT 1 FROM seguridad.ROL WHERE rol_id = 2)
    INSERT INTO seguridad.ROL (rol_id, codigo, nombre) VALUES (2, 'VENDEDOR', 'Vendedor');
GO

-- Estados de Pedido
IF NOT EXISTS (SELECT 1 FROM ventas.PEDIDO_ESTADO WHERE pedido_estado_id = 1)
    INSERT INTO ventas.PEDIDO_ESTADO (pedido_estado_id, codigo, nombre) VALUES (1, 'CONFIRMADO', 'Confirmado');

IF NOT EXISTS (SELECT 1 FROM ventas.PEDIDO_ESTADO WHERE pedido_estado_id = 2)
    INSERT INTO ventas.PEDIDO_ESTADO (pedido_estado_id, codigo, nombre) VALUES (2, 'ANULADO', 'Anulado');
GO

-- Estados de Pago
IF NOT EXISTS (SELECT 1 FROM ventas.PAGO_ESTADO WHERE pago_estado_id = 1)
    INSERT INTO ventas.PAGO_ESTADO (pago_estado_id, codigo, nombre) VALUES (1, 'PENDIENTE', 'Pendiente');

IF NOT EXISTS (SELECT 1 FROM ventas.PAGO_ESTADO WHERE pago_estado_id = 2)
    INSERT INTO ventas.PAGO_ESTADO (pago_estado_id, codigo, nombre) VALUES (2, 'CONFIRMADO', 'Confirmado');

IF NOT EXISTS (SELECT 1 FROM ventas.PAGO_ESTADO WHERE pago_estado_id = 3)
    INSERT INTO ventas.PAGO_ESTADO (pago_estado_id, codigo, nombre) VALUES (3, 'ANULADO', 'Anulado');
GO

-- Medios de Pago
IF NOT EXISTS (SELECT 1 FROM ventas.MEDIO_PAGO WHERE medio_pago_id = 1)
    INSERT INTO ventas.MEDIO_PAGO (medio_pago_id, codigo, nombre, activo) VALUES (1, 'EFECTIVO', 'Efectivo', 1);

IF NOT EXISTS (SELECT 1 FROM ventas.MEDIO_PAGO WHERE medio_pago_id = 2)
    INSERT INTO ventas.MEDIO_PAGO (medio_pago_id, codigo, nombre, activo) VALUES (2, 'YAPE', 'Yape / Plin', 1);

IF NOT EXISTS (SELECT 1 FROM ventas.MEDIO_PAGO WHERE medio_pago_id = 3)
    INSERT INTO ventas.MEDIO_PAGO (medio_pago_id, codigo, nombre, activo) VALUES (3, 'TRANSFERENCIA', 'Transferencia Bancaria', 1);
GO

-- Estados de Comprobante
IF NOT EXISTS (SELECT 1 FROM facturacion.COMPROBANTE_ESTADO WHERE comprobante_estado_id = 1)
    INSERT INTO facturacion.COMPROBANTE_ESTADO (comprobante_estado_id, codigo, nombre) VALUES (1, 'PENDIENTE', 'Pendiente');

IF NOT EXISTS (SELECT 1 FROM facturacion.COMPROBANTE_ESTADO WHERE comprobante_estado_id = 2)
    INSERT INTO facturacion.COMPROBANTE_ESTADO (comprobante_estado_id, codigo, nombre) VALUES (2, 'EMITIDO', 'Emitido');

IF NOT EXISTS (SELECT 1 FROM facturacion.COMPROBANTE_ESTADO WHERE comprobante_estado_id = 3)
    INSERT INTO facturacion.COMPROBANTE_ESTADO (comprobante_estado_id, codigo, nombre) VALUES (3, 'RECHAZADO', 'Rechazado');

IF NOT EXISTS (SELECT 1 FROM facturacion.COMPROBANTE_ESTADO WHERE comprobante_estado_id = 4)
    INSERT INTO facturacion.COMPROBANTE_ESTADO (comprobante_estado_id, codigo, nombre) VALUES (4, 'ENVIANDO', 'Enviando');
GO

-- Tienda Principal Inicial
IF NOT EXISTS (SELECT 1 FROM ventas.TIENDA WHERE codigo = 'TDA-01')
    INSERT INTO ventas.TIENDA (codigo, nombre, direccion, telefono, activo)
    VALUES ('TDA-01', N'SEDE PRINCIPAL', N'Av. Principal 100, Lima', NULL, 1);
GO

-- Series Iniciales de Facturación Electrónica
DECLARE @tienda_principal_id INT;
SELECT TOP 1 @tienda_principal_id = tienda_id
FROM ventas.TIENDA
WHERE codigo = 'TDA-01';

IF NOT EXISTS (SELECT 1 FROM facturacion.SERIE_COMPROBANTE WHERE tipo = 'BOLETA' AND serie = 'B001')
    INSERT INTO facturacion.SERIE_COMPROBANTE (tienda_id, tipo, serie, ultimo_correlativo, activo)
    VALUES (@tienda_principal_id, 'BOLETA', 'B001', 0, 1);

IF NOT EXISTS (SELECT 1 FROM facturacion.SERIE_COMPROBANTE WHERE tipo = 'FACTURA' AND serie = 'F001')
    INSERT INTO facturacion.SERIE_COMPROBANTE (tienda_id, tipo, serie, ultimo_correlativo, activo)
    VALUES (@tienda_principal_id, 'FACTURA', 'F001', 0, 1);
GO

-- Estados de Envío (Despacho)
IF NOT EXISTS (SELECT 1 FROM despacho.ENVIO_ESTADO WHERE envio_estado_id = 1)
    INSERT INTO despacho.ENVIO_ESTADO (envio_estado_id, codigo, nombre) VALUES (1, 'PENDIENTE', 'Pendiente');

IF NOT EXISTS (SELECT 1 FROM despacho.ENVIO_ESTADO WHERE envio_estado_id = 2)
    INSERT INTO despacho.ENVIO_ESTADO (envio_estado_id, codigo, nombre) VALUES (2, 'DESPACHADO', 'Despachado');

IF NOT EXISTS (SELECT 1 FROM despacho.ENVIO_ESTADO WHERE envio_estado_id = 3)
    INSERT INTO despacho.ENVIO_ESTADO (envio_estado_id, codigo, nombre) VALUES (3, 'ENTREGADO', 'Entregado');
GO

-- Transportistas Iniciales (datos ficticios)
IF NOT EXISTS (SELECT 1 FROM despacho.TRANSPORTISTA WHERE ruc = '20100000001')
    INSERT INTO despacho.TRANSPORTISTA (ruc, razon_social, activo)
    VALUES ('20100000001', N'TRANSPORTES LIMA EXPRESS S.A.C.', 1);

IF NOT EXISTS (SELECT 1 FROM despacho.TRANSPORTISTA WHERE ruc = '20100000002')
    INSERT INTO despacho.TRANSPORTISTA (ruc, razon_social, activo)
    VALUES ('20100000002', N'LOGISTICA COSTA SUR E.I.R.L.', 1);
GO

-- Categorías iniciales de Productos
IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'POLOS')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('POLOS', N'Polos', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'CAMISAS')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('CAMISAS', N'Camisas', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'PANTALONES')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('PANTALONES', N'Pantalones y Jeans', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'ABRIGOS')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('ABRIGOS', N'Poleras y Casacas', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'CALZADO')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('CALZADO', N'Calzado', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'ACCESORIOS')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('ACCESORIOS', N'Accesorios y Mochilas', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.CATEGORIA WHERE codigo = 'SERVICIOS')
    INSERT INTO inventario.CATEGORIA (codigo, nombre, activo) VALUES ('SERVICIOS', N'Servicios y Entregas', 1);
GO

-- Tipos de Movimiento de Inventario
IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 1)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (1, 'INGRESO_INICIAL', N'Ingreso inicial', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 2)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (2, 'INGRESO_COMPRA', N'Ingreso por compra', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 3)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (3, 'SALIDA_VENTA', N'Salida por venta POS', -1);

IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 4)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (4, 'AJUSTE_POSITIVO', N'Ajuste positivo', 1);

IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 5)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (5, 'AJUSTE_NEGATIVO', N'Ajuste negativo', -1);

IF NOT EXISTS (SELECT 1 FROM inventario.TIPO_MOVIMIENTO WHERE tipo_movimiento_id = 6)
    INSERT INTO inventario.TIPO_MOVIMIENTO (tipo_movimiento_id, codigo, nombre, signo) VALUES (6, 'DEVOLUCION_ANULACION', N'Reingreso por anulación', 1);
GO

-- Cliente genérico para boletas sin identificar (<= S/ 700)
IF NOT EXISTS (SELECT 1 FROM ventas.CLIENTE WHERE tipo_documento = '0' AND numero_documento = '00000000')
    INSERT INTO ventas.CLIENTE (tipo_documento, numero_documento, nombre, origen_datos, consultado_en)
    VALUES ('0', '00000000', N'CLIENTES VARIOS', 'SISTEMA', NULL);
GO