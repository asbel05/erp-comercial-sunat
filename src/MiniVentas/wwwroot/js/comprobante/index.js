(function () {
    'use strict';

    const modalEl = document.getElementById('modalDetalleComprobante');
    if (!modalEl) return;

    const el = {
        titulo: document.getElementById('modalDetalleComprobanteLabel'),
        estado: document.getElementById('compDetalleEstado'),
        subtitulo: document.getElementById('compDetalleSubtitulo'),
        cargando: document.getElementById('compDetalleCargando'),
        error: document.getElementById('compDetalleError'),
        contenido: document.getElementById('compDetalleContenido'),
        receptorNombre: document.getElementById('compDetalleReceptorNombre'),
        receptorDoc: document.getElementById('compDetalleReceptorDoc'),
        tienda: document.getElementById('compDetalleTienda'),
        origen: document.getElementById('compDetalleOrigen'),
        sunatBloque: document.getElementById('compDetalleSunatBloque'),
        cdrCodigo: document.getElementById('compDetalleCdrCodigo'),
        cdrMensaje: document.getElementById('compDetalleCdrMensaje'),
        itemsBody: document.getElementById('compDetalleItemsBody'),
        pagosLista: document.getElementById('compDetallePagosLista'),
        filaGravada: document.getElementById('compDetalleFilaGravada'),
        subtotal: document.getElementById('compDetalleSubtotal'),
        filaExonerada: document.getElementById('compDetalleFilaExonerada'),
        exonerada: document.getElementById('compDetalleExonerada'),
        filaInafecta: document.getElementById('compDetalleFilaInafecta'),
        inafecta: document.getElementById('compDetalleInafecta'),
        igv: document.getElementById('compDetalleIgv'),
        total: document.getElementById('compDetalleTotal'),
        btnImprimir: document.getElementById('btnImprimirComprobanteDetalle')
    };

    function formatearSoles(monto) {
        return 'S/ ' + Number(monto || 0).toFixed(2);
    }

    function etiquetaDoc(codigo) {
        switch (codigo) {
            case '1': return 'DNI';
            case '6': return 'RUC';
            case '4': return 'CE';
            case '7': return 'PASAPORTE';
            default: return 'Sin documento';
        }
    }

    function claseEstadoComprobante(codigo) {
        switch (codigo) {
            case 'EMITIDO': return 'badge bg-success';
            case 'RECHAZADO': return 'badge bg-danger';
            case 'ENVIANDO': return 'badge bg-info';
            default: return 'badge bg-warning';
        }
    }

    function formatearFechaHoraPeru(fechaUtcIso) {
        if (!fechaUtcIso) return '';
        const isoConZ = fechaUtcIso.endsWith('Z') ? fechaUtcIso : fechaUtcIso + 'Z';
        const fecha = new Date(isoConZ);
        if (Number.isNaN(fecha.getTime())) return '';

        return new Intl.DateTimeFormat('es-PE', {
            timeZone: 'America/Lima',
            day: '2-digit',
            month: '2-digit',
            year: 'numeric',
            hour: '2-digit',
            minute: '2-digit',
            hour12: false
        }).format(fecha);
    }

    function renderDetalle(venta) {
        const tipoEtiqueta = venta.tipoComprobante === 'FACTURA'
            ? 'Factura Electrónica'
            : 'Boleta de Venta Electrónica';

        el.titulo.textContent = venta.numeroComprobante || 'Comprobante';
        el.estado.className = claseEstadoComprobante(venta.comprobanteEstadoCodigo);
        el.estado.textContent = venta.comprobanteEstadoNombre || 'Pendiente';

        const pedidoCodigo = `PED-${String(venta.pedidoId).padStart(6, '0')}`;
        const fechaReg = formatearFechaHoraPeru(venta.registradoEnUtc);
        const fechaEmi = venta.emitidoEnUtc
            ? ` · Emitido: ${formatearFechaHoraPeru(venta.emitidoEnUtc)}`
            : ' · Sin envío SUNAT';
        el.subtitulo.textContent = `${tipoEtiqueta} · ${pedidoCodigo} · ${fechaReg}${fechaEmi}`;

        el.receptorNombre.textContent = venta.receptorNombre;
        el.receptorDoc.textContent = venta.receptorTipoDoc === '0'
            ? 'Sin documento'
            : `${etiquetaDoc(venta.receptorTipoDoc)} · ${venta.receptorNumeroDoc}`;

        el.tienda.textContent = `${venta.tiendaCodigo} · ${venta.tiendaNombre}`;
        el.origen.textContent = `Vendedor: ${venta.vendedorNombre} (${venta.codigoVendedor})`;

        if (venta.sunatCodigoCdr || venta.sunatMensaje) {
            el.cdrCodigo.className = claseEstadoComprobante(venta.comprobanteEstadoCodigo) + ' mv-tabular';
            el.cdrCodigo.textContent = venta.sunatCodigoCdr ? `CDR ${venta.sunatCodigoCdr}` : 'SUNAT';
            el.cdrMensaje.textContent = venta.sunatMensaje || 'Sin detalle adicional.';
            el.sunatBloque.classList.remove('d-none');
        } else {
            el.sunatBloque.classList.add('d-none');
        }

        el.itemsBody.innerHTML = '';
        (venta.detalles || []).forEach(d => {
            const tr = document.createElement('tr');

            const tdSku = document.createElement('td');
            tdSku.className = 'ps-3 text-nowrap';
            const badge = document.createElement('span');
            badge.className = 'badge bg-primary';
            badge.textContent = d.sku;
            tdSku.appendChild(badge);

            const tdUnd = document.createElement('td');
            tdUnd.className = 'text-center text-muted text-nowrap';
            tdUnd.textContent = d.unidadMedida || 'NIU';

            const tdDesc = document.createElement('td');
            tdDesc.className = 'fw-medium';
            tdDesc.textContent = d.descripcion;

            const tdCant = document.createElement('td');
            tdCant.className = 'text-center mv-tabular';
            tdCant.textContent = Number(d.cantidad).toString();

            const tdPrecio = document.createElement('td');
            tdPrecio.className = 'text-end text-muted text-nowrap mv-tabular';
            tdPrecio.textContent = formatearSoles(d.precioUnitario);

            const tdImp = document.createElement('td');
            tdImp.className = 'text-end pe-3 fw-semibold text-nowrap mv-tabular';
            tdImp.textContent = formatearSoles(d.importe);

            tr.appendChild(tdSku);
            tr.appendChild(tdUnd);
            tr.appendChild(tdDesc);
            tr.appendChild(tdCant);
            tr.appendChild(tdPrecio);
            tr.appendChild(tdImp);
            el.itemsBody.appendChild(tr);
        });

        el.pagosLista.innerHTML = '';
        (venta.pagos || []).forEach(p => {
            const fila = document.createElement('div');
            fila.className = 'd-flex justify-content-between gap-2 mv-tabular';

            const izq = document.createElement('span');
            izq.textContent = p.referencia ? `${p.medioNombre} · Ref. ${p.referencia}` : p.medioNombre;

            const der = document.createElement('strong');
            der.textContent = formatearSoles(p.monto);

            fila.appendChild(izq);
            fila.appendChild(der);
            el.pagosLista.appendChild(fila);
        });

        const detalles = venta.detalles || [];
        let totalExonerada = 0;
        let totalInafecta = 0;
        detalles.forEach(d => {
            const importe = Number(d.importe || 0);
            if (d.tipoAfectacionIgv === '20') totalExonerada += importe;
            else if (d.tipoAfectacionIgv === '30') totalInafecta += importe;
        });
        totalExonerada = Math.round((totalExonerada + Number.EPSILON) * 100) / 100;
        totalInafecta = Math.round((totalInafecta + Number.EPSILON) * 100) / 100;
        const totalGravada = Math.max(0, Math.round((Number(venta.subtotal || 0) - totalExonerada - totalInafecta + Number.EPSILON) * 100) / 100);

        if (el.filaGravada) {
            el.filaGravada.classList.toggle('d-none', totalGravada <= 0 && (totalExonerada > 0 || totalInafecta > 0));
        }
        el.subtotal.textContent = formatearSoles(totalGravada);

        if (el.filaExonerada && el.exonerada) {
            el.filaExonerada.classList.toggle('d-none', totalExonerada <= 0);
            el.exonerada.textContent = formatearSoles(totalExonerada);
        }
        if (el.filaInafecta && el.inafecta) {
            el.filaInafecta.classList.toggle('d-none', totalInafecta <= 0);
            el.inafecta.textContent = formatearSoles(totalInafecta);
        }
        el.igv.textContent = formatearSoles(venta.igv);
        el.total.textContent = formatearSoles(venta.total);
    }

    modalEl.addEventListener('show.bs.modal', async function (event) {
        const boton = event.relatedTarget;
        if (!boton) return;

        const url = boton.getAttribute('data-url');
        const comprobanteUrl = boton.getAttribute('data-comprobante-url') || '';

        el.titulo.textContent = 'Detalle de Comprobante';
        el.estado.className = 'badge bg-warning d-none';
        el.estado.textContent = '';
        el.subtitulo.textContent = '';
        el.btnImprimir.setAttribute('data-print-url', comprobanteUrl);
        el.error.classList.add('d-none');
        el.contenido.classList.add('d-none');
        el.cargando.classList.remove('d-none');

        try {
            const resp = await fetch(url, { headers: { Accept: 'application/json' } });
            if (!resp.ok) throw new Error('No se pudo cargar el detalle del comprobante.');

            const venta = await resp.json();
            renderDetalle(venta);
            el.cargando.classList.add('d-none');
            el.contenido.classList.remove('d-none');
        } catch (err) {
            el.cargando.classList.add('d-none');
            el.error.textContent = err.message || 'Ocurrió un error al consultar el comprobante.';
            el.error.classList.remove('d-none');
        }
    });

    const modalEnviarEl = document.getElementById('modalEnviarSunat');
    const formEnviar = document.getElementById('formEnviarSunat');
    const btnConfirmarEnvio = document.getElementById('btnConfirmarEnvioSunat');

    if (modalEnviarEl && formEnviar && btnConfirmarEnvio) {
        const inputPedidoId = document.getElementById('sunatEnviarPedidoId');
        const txtNumero = document.getElementById('sunatEnviarNumero');
        const txtReceptor = document.getElementById('sunatEnviarReceptor');
        const txtTotal = document.getElementById('sunatEnviarTotal');
        const htmlBotonOriginal = btnConfirmarEnvio.innerHTML;

        modalEnviarEl.addEventListener('show.bs.modal', function (event) {
            const boton = event.relatedTarget;
            if (!boton) return;

            inputPedidoId.value = boton.getAttribute('data-pedido-id') || '';
            const tipo = boton.getAttribute('data-tipo') || '';
            const numero = boton.getAttribute('data-numero') || '';
            txtNumero.textContent = tipo ? `${tipo} ${numero}` : numero;
            txtReceptor.textContent = boton.getAttribute('data-receptor') || '';
            txtTotal.textContent = 'S/ ' + (boton.getAttribute('data-total') || '0.00');

            btnConfirmarEnvio.disabled = false;
            btnConfirmarEnvio.innerHTML = htmlBotonOriginal;
        });

        formEnviar.addEventListener('submit', function () {
            btnConfirmarEnvio.disabled = true;
            btnConfirmarEnvio.innerHTML = '<span class="spinner-border spinner-border-sm me-1" role="status" aria-hidden="true"></span>Enviando a SUNAT...';
        });

        modalEnviarEl.addEventListener('hidden.bs.modal', function () {
            btnConfirmarEnvio.disabled = false;
            btnConfirmarEnvio.innerHTML = htmlBotonOriginal;
        });
    }
})();
