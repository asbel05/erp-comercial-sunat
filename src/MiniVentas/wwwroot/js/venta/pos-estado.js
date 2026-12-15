(function () {
    'use strict';

    const scriptContexto = document.getElementById('posContextoData');
    if (!scriptContexto) return;

    const contexto = JSON.parse(scriptContexto.textContent || '{}');
    const csrfInput = document.querySelector('#posAntiForgeryForm input[name="__RequestVerificationToken"]');
    const csrfToken = csrfInput ? csrfInput.value : '';
    const mediosPago = Array.isArray(contexto.mediosPago) ? contexto.mediosPago : [];

    let contadorPagos = 1;

    function redondear2(valor) {
        return Math.round((valor + Number.EPSILON) * 100) / 100;
    }

    function formatearSoles(monto) {
        return 'S/ ' + Number(monto || 0).toFixed(2);
    }

    function formatearCantidad(valor) {
        const num = Number(valor || 0);
        if (!Number.isFinite(num)) return '0';
        if (Number.isInteger(num)) return String(num);
        return num.toFixed(3).replace(/\.?0+$/, '');
    }

    function parsearMonto(texto) {
        const num = parseFloat(String(texto || '').replace(',', '.'));
        return Number.isFinite(num) && num > 0 ? redondear2(num) : 0;
    }

    function etiquetaTipoDocumento(codigo) {
        switch (codigo) {
            case '1': return 'DNI';
            case '6': return 'RUC';
            case '4': return 'CE';
            case '7': return 'PASAPORTE';
            case '0': return 'VARIOS';
            default: return 'DOC';
        }
    }

    function claseBadgeDocumento(codigo) {
        switch (codigo) {
            case '1': return 'badge bg-primary';
            case '6': return 'badge bg-dark';
            case '4': return 'badge bg-info';
            default: return 'badge bg-secondary';
        }
    }

    function obtenerMedioEfectivo() {
        return mediosPago.find(m => m.codigo === 'EFECTIVO') || mediosPago[0] || null;
    }

    function obtenerMedioPorId(id) {
        return mediosPago.find(m => Number(m.medioPagoId) === Number(id)) || null;
    }

    function esMedioEfectivo(medioPagoId) {
        const medio = obtenerMedioPorId(medioPagoId);
        return Boolean(medio && medio.codigo === 'EFECTIVO');
    }

    function crearPagoInicial(medioPagoId, montoInicial) {
        const medioBase = medioPagoId
            ? obtenerMedioPorId(medioPagoId)
            : obtenerMedioEfectivo();

        return {
            idLocal: contadorPagos++,
            medioPagoId: medioBase ? Number(medioBase.medioPagoId) : 1,
            montoTexto: montoInicial && montoInicial > 0 ? Number(montoInicial).toFixed(2) : '',
            referencia: ''
        };
    }

    const estado = {
        operacionId: contexto.operacionId,
        tipoComprobante: (contexto.series || []).some(s => s.tipo === 'BOLETA') ? 'BOLETA' : 'FACTURA',
        cliente: contexto.clienteVarios ? { ...contexto.clienteVarios } : null,
        carrito: [],
        pagos: [crearPagoInicial()],
        registrando: false
    };

    function etiquetaAfectacionIgv(codigo) {
        switch (codigo) {
            case '20': return 'Exonerado';
            case '30': return 'Inafecto';
            default: return 'IGV 18%';
        }
    }

    function calcularTotales() {
        let totalGravadoConIgv = 0;
        let exonerada = 0;
        let inafecta = 0;

        estado.carrito.forEach(item => {
            const importe = redondear2(item.cantidad * item.precioVenta);
            const afectacion = item.tipoAfectacionIgv || '10';
            if (afectacion === '20') {
                exonerada = redondear2(exonerada + importe);
            } else if (afectacion === '30') {
                inafecta = redondear2(inafecta + importe);
            } else {
                totalGravadoConIgv = redondear2(totalGravadoConIgv + importe);
            }
        });

        const gravada = redondear2(totalGravadoConIgv / 1.18);
        const igv = redondear2(totalGravadoConIgv - gravada);
        const subtotal = redondear2(gravada + exonerada + inafecta);
        const total = redondear2(totalGravadoConIgv + exonerada + inafecta);
        return { gravada, exonerada, inafecta, subtotal, igv, total };
    }

    function calcularPagos() {
        let totalDigital = 0;
        let totalEfectivo = 0;
        let faltaReferencia = false;
        let tieneMontoInvalido = false;

        estado.pagos.forEach(p => {
            const monto = parsearMonto(p.montoTexto);
            if (monto <= 0) {
                tieneMontoInvalido = true;
            }
            if (esMedioEfectivo(p.medioPagoId)) {
                totalEfectivo = redondear2(totalEfectivo + monto);
            } else {
                totalDigital = redondear2(totalDigital + monto);
                if (!p.referencia || !p.referencia.trim()) {
                    faltaReferencia = true;
                }
            }
        });

        const totalRecibido = redondear2(totalDigital + totalEfectivo);
        return { totalDigital, totalEfectivo, totalRecibido, faltaReferencia, tieneMontoInvalido };
    }

    function evaluarReglasFiscales(total) {
        if (!estado.cliente) {
            return 'Selecciona un cliente para continuar.';
        }

        if (estado.tipoComprobante === 'FACTURA' && estado.cliente.tipoDocumento !== '6') {
            return 'La factura requiere seleccionar un cliente con RUC.';
        }

        if (estado.tipoComprobante === 'BOLETA' && estado.cliente.tipoDocumento === '0' && total > 700) {
            return 'Una boleta mayor a S/ 700.00 requiere identificar al cliente.';
        }

        return null;
    }

    window.MiniVentasPos = {
        contexto,
        csrfToken,
        mediosPago,
        estado,
        redondear2,
        formatearSoles,
        formatearCantidad,
        parsearMonto,
        etiquetaTipoDocumento,
        claseBadgeDocumento,
        etiquetaAfectacionIgv,
        obtenerMedioEfectivo,
        obtenerMedioPorId,
        esMedioEfectivo,
        crearPagoInicial,
        calcularTotales,
        calcularPagos,
        evaluarReglasFiscales,
        ui: {
            renderCarrito: function () { },
            renderCliente: function () { },
            renderTipoComprobante: function () { },
            actualizarResumen: function () { },
            mostrarErrorVenta: function () { },
            mostrarAlertaCatalogo: function () { }
        }
    };
})();
