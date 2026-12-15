(function () {
    'use strict';

    const inputCosto = document.getElementById('PrecioCosto');
    const inputVenta = document.getElementById('PrecioVenta');
    const selectUnidad = document.getElementById('UnidadMedida');
    const selectAfectacion = document.getElementById('TipoAfectacionIgv');
    const chkStock = document.getElementById('chkControlaStock');
    const avisoServicio = document.getElementById('avisoServicioStock');

    const elSinIgv = document.getElementById('calcValorSinIgv');
    const elIgvEtiqueta = document.getElementById('calcIgvEtiqueta');
    const elIgv = document.getElementById('calcIgv');
    const elMargen = document.getElementById('calcMargen');
    const elUtilidad = document.getElementById('calcUtilidad');
    const elVariacion = document.getElementById('calcVariacion');

    function obtenerTipoAfectacion() {
        if (selectAfectacion) return selectAfectacion.value || '10';
        if (inputVenta) return inputVenta.getAttribute('data-afectacion-igv') || '10';
        return '10';
    }

    function etiquetaAfectacion(codigo) {
        if (codigo === '20') return 'Exonerado (0%)';
        if (codigo === '30') return 'Inafecto (0%)';
        return 'IGV (18%)';
    }

    function parsearNumero(input) {
        if (!input) return null;
        const texto = String(input.value || '').trim().replace(',', '.');
        if (!texto) return null;
        const num = Number(texto);
        return Number.isFinite(num) && num >= 0 ? num : null;
    }

    function formatearSoles(monto) {
        return 'S/ ' + Number(monto).toFixed(2);
    }

    function actualizarCalculo() {
        if (!inputVenta) return;

        const venta = parsearNumero(inputVenta);
        const costo = parsearNumero(inputCosto);
        const afectacion = obtenerTipoAfectacion();

        if (elIgvEtiqueta) elIgvEtiqueta.textContent = etiquetaAfectacion(afectacion);

        if (venta === null || venta <= 0) {
            if (elSinIgv) elSinIgv.textContent = 'S/ 0.00';
            if (elIgv) elIgv.textContent = 'S/ 0.00';
            if (elMargen) elMargen.textContent = '—';
            if (elUtilidad) elUtilidad.textContent = '—';
            if (elVariacion) elVariacion.textContent = '—';
            return;
        }

        const aplicaIgv = afectacion === '10';
        const valorSinIgv = aplicaIgv
            ? Math.round((venta / 1.18 + Number.EPSILON) * 100) / 100
            : Math.round((venta + Number.EPSILON) * 100) / 100;
        const igv = aplicaIgv
            ? Math.round((venta - valorSinIgv + Number.EPSILON) * 100) / 100
            : 0;

        if (elSinIgv) elSinIgv.textContent = formatearSoles(valorSinIgv);
        if (elIgv) elIgv.textContent = formatearSoles(igv);

        if (costo !== null) {
            const utilidad = Math.round((venta - costo + Number.EPSILON) * 100) / 100;
            const margen = ((venta - costo) / venta) * 100;
            if (elMargen) elMargen.textContent = `${margen.toFixed(1)}%`;
            if (elUtilidad) elUtilidad.textContent = formatearSoles(utilidad);
        } else {
            if (elMargen) elMargen.textContent = '—';
            if (elUtilidad) elUtilidad.textContent = '—';
        }

        if (elVariacion) {
            const actualAttr = inputVenta.getAttribute('data-precio-actual');
            const actual = actualAttr ? Number(actualAttr) : null;
            if (actual !== null && Number.isFinite(actual) && actual > 0) {
                const diff = Math.round((venta - actual + Number.EPSILON) * 100) / 100;
                if (diff === 0) {
                    elVariacion.textContent = 'Sin cambio';
                } else {
                    const signo = diff > 0 ? '+' : '-';
                    const pct = (Math.abs(diff) / actual) * 100;
                    elVariacion.textContent = `${signo}S/ ${Math.abs(diff).toFixed(2)} (${signo}${pct.toFixed(1)}%)`;
                }
            }
        }
    }

    function sincronizarUnidadStock() {
        if (!selectUnidad || !chkStock) return;
        const esServicio = selectUnidad.value === 'ZZ';

        if (esServicio) {
            chkStock.checked = false;
            chkStock.disabled = true;
            if (avisoServicio) avisoServicio.classList.remove('d-none');
        } else {
            chkStock.disabled = false;
            if (avisoServicio) avisoServicio.classList.add('d-none');
        }
    }

    if (inputVenta) {
        inputVenta.addEventListener('input', actualizarCalculo);
        if (inputCosto) inputCosto.addEventListener('input', actualizarCalculo);
        if (selectAfectacion) selectAfectacion.addEventListener('change', actualizarCalculo);
        actualizarCalculo();
    }

    if (selectUnidad) {
        selectUnidad.addEventListener('change', sincronizarUnidadStock);
        sincronizarUnidadStock();
    }
})();
