(function () {
    'use strict';

    const pos = window.MiniVentasPos;
    if (!pos) return;

    const {
        estado,
        contexto,
        csrfToken,
        mediosPago,
        redondear2,
        formatearSoles,
        parsearMonto,
        etiquetaTipoDocumento,
        obtenerMedioEfectivo,
        esMedioEfectivo,
        crearPagoInicial,
        calcularTotales,
        calcularPagos,
        evaluarReglasFiscales
    } = pos;

    const el = {
        inputBuscarProducto: document.getElementById('inputBuscarProducto'),
        alertaFiscal: document.getElementById('posAlertaFiscal'),
        filaGravada: document.getElementById('posFilaGravada'),
        etiquetaGravada: document.getElementById('posEtiquetaGravada'),
        subtotal: document.getElementById('posSubtotal'),
        filaExonerada: document.getElementById('posFilaExonerada'),
        exonerada: document.getElementById('posExonerada'),
        filaInafecta: document.getElementById('posFilaInafecta'),
        inafecta: document.getElementById('posInafecta'),
        igv: document.getElementById('posIgv'),
        total: document.getElementById('posTotal'),

        btnPagoExacto: document.getElementById('btnPagoExacto'),
        btnAgregarPago: document.getElementById('btnAgregarPago'),
        pagosLista: document.getElementById('posPagosLista'),
        totalRecibido: document.getElementById('posTotalRecibido'),
        balanceBadge: document.getElementById('posBalanceBadge'),

        chkConEnvio: document.getElementById('chkConEnvio'),
        bloqueEnvioPos: document.getElementById('bloqueEnvioPos'),
        envioPuntoLlegada: document.getElementById('envioPuntoLlegada'),
        envioModalidad: document.getElementById('envioModalidad'),
        envioFechaProgramada: document.getElementById('envioFechaProgramada'),
        bloqueTransportistaPos: document.getElementById('bloqueTransportistaPos'),
        envioTransportistaId: document.getElementById('envioTransportistaId'),

        errorVenta: document.getElementById('posErrorVenta'),
        btnRegistrarVenta: document.getElementById('btnRegistrarVenta'),
        btnRegistrarVentaTexto: document.getElementById('btnRegistrarVentaTexto'),

        modalVentaEl: document.getElementById('modalVentaRegistrada'),
        exitoAvisoDuplicado: document.getElementById('exitoAvisoDuplicado'),
        exitoTipoComprobante: document.getElementById('exitoTipoComprobante'),
        exitoNumeroComprobante: document.getElementById('exitoNumeroComprobante'),
        exitoEstadoComprobante: document.getElementById('exitoEstadoComprobante'),
        exitoCliente: document.getElementById('exitoCliente'),
        exitoSubtotal: document.getElementById('exitoSubtotal'),
        exitoIgv: document.getElementById('exitoIgv'),
        exitoTotal: document.getElementById('exitoTotal'),
        exitoRecibido: document.getElementById('exitoRecibido'),
        exitoBloqueVuelto: document.getElementById('exitoBloqueVuelto'),
        exitoVuelto: document.getElementById('exitoVuelto'),
        exitoBloqueEnvio: document.getElementById('exitoBloqueEnvio'),
        exitoEnvioTexto: document.getElementById('exitoEnvioTexto'),
        btnImprimirPedidoModal: document.getElementById('btnImprimirPedidoModal'),
        btnImprimirComprobanteModal: document.getElementById('btnImprimirComprobanteModal'),
        btnNuevaVentaModal: document.getElementById('btnNuevaVentaModal')
    };

    const modalVenta = el.modalVentaEl ? bootstrap.Modal.getOrCreateInstance(el.modalVentaEl) : null;

    function mostrarErrorVenta(mensaje) {
        if (!mensaje) {
            el.errorVenta.textContent = '';
            el.errorVenta.classList.add('d-none');
            return;
        }
        el.errorVenta.textContent = mensaje;
        el.errorVenta.classList.remove('d-none');
    }

    function actualizarBalanceYBoton() {
        const { gravada, exonerada, inafecta, subtotal, igv, total } = calcularTotales();
        const { totalDigital, totalEfectivo, totalRecibido } = calcularPagos();

        const tieneNoGravado = exonerada > 0 || inafecta > 0;
        if (el.filaGravada) {
            el.filaGravada.classList.toggle('d-none', tieneNoGravado && gravada <= 0);
        }
        if (el.etiquetaGravada) {
            el.etiquetaGravada.textContent = tieneNoGravado ? 'Op. Gravada' : 'Subtotal';
        }
        el.subtotal.textContent = formatearSoles(tieneNoGravado ? gravada : subtotal);

        if (el.filaExonerada && el.exonerada) {
            el.filaExonerada.classList.toggle('d-none', exonerada <= 0);
            el.exonerada.textContent = formatearSoles(exonerada);
        }
        if (el.filaInafecta && el.inafecta) {
            el.filaInafecta.classList.toggle('d-none', inafecta <= 0);
            el.inafecta.textContent = formatearSoles(inafecta);
        }

        el.igv.textContent = formatearSoles(igv);
        el.total.textContent = formatearSoles(total);
        el.totalRecibido.textContent = formatearSoles(totalRecibido);

        const avisoFiscal = evaluarReglasFiscales(total);
        if (avisoFiscal) {
            el.alertaFiscal.textContent = avisoFiscal;
            el.alertaFiscal.classList.remove('d-none');
        } else {
            el.alertaFiscal.textContent = '';
            el.alertaFiscal.classList.add('d-none');
        }

        if (total <= 0) {
            el.balanceBadge.className = 'badge bg-secondary';
            el.balanceBadge.textContent = 'Sin productos';
        } else if (totalDigital > total) {
            el.balanceBadge.className = 'badge bg-danger';
            el.balanceBadge.textContent = 'Digital excede total';
        } else if (totalDigital === total && totalEfectivo > 0) {
            el.balanceBadge.className = 'badge bg-danger';
            el.balanceBadge.textContent = 'Quita efectivo sobrante';
        } else if (totalRecibido < total) {
            el.balanceBadge.className = 'badge bg-warning';
            el.balanceBadge.textContent = `Falta ${formatearSoles(redondear2(total - totalRecibido))}`;
        } else if (totalRecibido > total) {
            el.balanceBadge.className = 'badge bg-success';
            el.balanceBadge.textContent = `Vuelto: ${formatearSoles(redondear2(totalRecibido - total))}`;
        } else {
            el.balanceBadge.className = 'badge bg-success';
            el.balanceBadge.textContent = 'Cubierto exacto';
        }

        el.btnRegistrarVentaTexto.textContent = estado.registrando
            ? 'Registrando venta...'
            : `Registrar Venta · ${formatearSoles(total)}`;

        el.btnRegistrarVenta.disabled = estado.registrando || estado.carrito.length === 0 || Boolean(avisoFiscal);
    }

    function renderPagos() {
        el.pagosLista.innerHTML = '';

        estado.pagos.forEach((pago) => {
            const esEfectivo = esMedioEfectivo(pago.medioPagoId);

            const card = document.createElement('div');
            card.className = 'pos-pago-item';

            const fila = document.createElement('div');
            fila.className = 'd-flex align-items-center gap-2';

            const select = document.createElement('select');
            select.className = 'form-select form-select-sm flex-grow-1';
            select.setAttribute('aria-label', 'Medio de pago');
            mediosPago.forEach(m => {
                const opt = document.createElement('option');
                opt.value = String(m.medioPagoId);
                opt.textContent = m.nombre;
                if (Number(m.medioPagoId) === Number(pago.medioPagoId)) {
                    opt.selected = true;
                }
                select.appendChild(opt);
            });
            select.addEventListener('change', () => {
                pago.medioPagoId = Number(select.value);
                if (esMedioEfectivo(pago.medioPagoId)) {
                    pago.referencia = '';
                }
                mostrarErrorVenta(null);
                renderPagos();
            });

            const inputGroup = document.createElement('div');
            inputGroup.className = 'input-group input-group-sm pos-pago-monto';

            const prefijo = document.createElement('span');
            prefijo.className = 'input-group-text';
            prefijo.textContent = 'S/';

            const inputMonto = document.createElement('input');
            inputMonto.type = 'number';
            inputMonto.step = '0.01';
            inputMonto.min = '0.01';
            inputMonto.className = 'form-control text-end';
            inputMonto.value = pago.montoTexto;
            inputMonto.setAttribute('aria-label', 'Monto de pago');
            inputMonto.addEventListener('input', () => {
                pago.montoTexto = inputMonto.value;
                mostrarErrorVenta(null);
                actualizarBalanceYBoton();
            });

            inputGroup.appendChild(prefijo);
            inputGroup.appendChild(inputMonto);

            fila.appendChild(select);
            fila.appendChild(inputGroup);

            if (estado.pagos.length > 1) {
                const btnQuitar = document.createElement('button');
                btnQuitar.type = 'button';
                btnQuitar.className = 'btn btn-sm btn-danger flex-shrink-0';
                btnQuitar.title = 'Quitar pago';
                btnQuitar.innerHTML = '<i class="bi bi-x-lg"></i>';
                btnQuitar.addEventListener('click', () => {
                    estado.pagos = estado.pagos.filter(p => p.idLocal !== pago.idLocal);
                    mostrarErrorVenta(null);
                    renderPagos();
                });
                fila.appendChild(btnQuitar);
            }

            card.appendChild(fila);

            if (!esEfectivo) {
                const refWrap = document.createElement('div');
                refWrap.className = 'mt-2';

                const inputRef = document.createElement('input');
                inputRef.type = 'text';
                inputRef.maxLength = 100;
                inputRef.className = 'form-control form-control-sm';
                inputRef.value = pago.referencia;
                inputRef.placeholder = 'N° de operación / referencia';
                inputRef.setAttribute('aria-label', 'Número de operación');
                inputRef.addEventListener('input', () => {
                    pago.referencia = inputRef.value;
                    mostrarErrorVenta(null);
                });

                refWrap.appendChild(inputRef);
                card.appendChild(refWrap);
            }

            el.pagosLista.appendChild(card);
        });

        actualizarBalanceYBoton();
    }

    function actualizarSeccionEnvio() {
        const activo = el.chkConEnvio.checked;
        el.bloqueEnvioPos.classList.toggle('d-none', !activo);
        const esPublico = el.envioModalidad.value === 'PUBLICO';
        el.bloqueTransportistaPos.classList.toggle('d-none', !esPublico);
        if (!esPublico) {
            el.envioTransportistaId.value = '';
        }
    }

    function validarAntesDeRegistrar() {
        const { total } = calcularTotales();
        if (estado.carrito.length === 0 || total <= 0) {
            return 'Agrega al menos un producto al pedido.';
        }

        const sinStock = estado.carrito.find(i => i.controlaStock && i.stockDisponible !== null && i.cantidad > i.stockDisponible);
        if (sinStock) {
            return `La cantidad de "${sinStock.nombre}" supera el stock disponible en tu tienda.`;
        }

        const avisoFiscal = evaluarReglasFiscales(total);
        if (avisoFiscal) {
            return avisoFiscal;
        }

        const { totalDigital, totalEfectivo, totalRecibido, faltaReferencia, tieneMontoInvalido } = calcularPagos();
        if (estado.pagos.length === 0 || tieneMontoInvalido) {
            return 'Ingresa un monto mayor a cero en cada línea de pago.';
        }

        if (faltaReferencia) {
            return 'Los pagos digitales requieren ingresar el número de operación.';
        }

        if (totalDigital > total) {
            return 'Los pagos digitales no pueden superar el total del pedido.';
        }

        if (totalDigital === total && totalEfectivo > 0) {
            return 'El total ya está cubierto por los pagos digitales; quita el pago en efectivo.';
        }

        if (totalRecibido < total) {
            return `Falta cubrir ${formatearSoles(redondear2(total - totalRecibido))} para completar la venta.`;
        }

        if (el.chkConEnvio.checked) {
            const direccion = el.envioPuntoLlegada.value.trim();
            if (direccion.length < 5) {
                return 'Ingresa una dirección de entrega válida (mínimo 5 caracteres).';
            }
            if (el.envioModalidad.value === 'PUBLICO' && !el.envioTransportistaId.value) {
                return 'Selecciona un transportista activo para envío público.';
            }
        }

        return null;
    }

    function reiniciarPosParaNuevaVenta(siguienteOperacionId) {
        if (siguienteOperacionId) {
            estado.operacionId = siguienteOperacionId;
        }
        estado.carrito = [];
        estado.pagos = [crearPagoInicial()];

        el.chkConEnvio.checked = false;
        el.envioPuntoLlegada.value = '';
        el.envioModalidad.value = 'PRIVADO';
        el.envioFechaProgramada.value = '';
        el.envioTransportistaId.value = '';
        actualizarSeccionEnvio();

        if (estado.tipoComprobante === 'BOLETA' && contexto.clienteVarios) {
            estado.cliente = { ...contexto.clienteVarios };
        }

        mostrarErrorVenta(null);
        pos.ui.mostrarAlertaCatalogo(null);
        pos.ui.renderCliente();
        renderPagos();
        pos.ui.renderCarrito();
    }

    function mostrarModalExito(venta) {
        el.exitoAvisoDuplicado.classList.toggle('d-none', !venta.esDuplicado);
        el.exitoTipoComprobante.textContent = venta.tipoComprobante === 'FACTURA'
            ? 'FACTURA ELECTRÓNICA'
            : 'BOLETA DE VENTA ELECTRÓNICA';
        el.exitoNumeroComprobante.textContent = venta.numeroComprobante;
        el.exitoEstadoComprobante.textContent = venta.comprobanteEstadoCodigo === 'PENDIENTE'
            ? 'Pendiente de envío SUNAT'
            : venta.comprobanteEstadoNombre;

        const docTexto = venta.receptorTipoDoc === '0'
            ? ''
            : ` (${etiquetaTipoDocumento(venta.receptorTipoDoc)} ${venta.receptorNumeroDoc})`;
        el.exitoCliente.textContent = `${venta.receptorNombre}${docTexto}`;
        el.exitoSubtotal.textContent = formatearSoles(venta.subtotal);
        el.exitoIgv.textContent = formatearSoles(venta.igv);
        el.exitoTotal.textContent = formatearSoles(venta.total);
        el.exitoRecibido.textContent = formatearSoles(venta.totalRecibido);

        const vuelto = Number(venta.vuelto || 0);
        if (vuelto > 0) {
            el.exitoVuelto.textContent = formatearSoles(vuelto);
            el.exitoBloqueVuelto.classList.remove('d-none');
        } else {
            el.exitoBloqueVuelto.classList.add('d-none');
        }

        if (venta.envio) {
            const mod = venta.envio.modalidad === 'PUBLICO' ? 'Envío público' : 'Envío privado';
            const trans = venta.envio.transportistaRazonSocial ? ` · ${venta.envio.transportistaRazonSocial}` : '';
            el.exitoEnvioTexto.textContent = `${mod}: ${venta.envio.puntoLlegada}${trans}`;
            el.exitoBloqueEnvio.classList.remove('d-none');
        } else {
            el.exitoBloqueEnvio.classList.add('d-none');
        }

        el.btnImprimirPedidoModal.setAttribute('data-print-url', `${contexto.urls.pedido}/${venta.pedidoId}`);
        el.btnImprimirComprobanteModal.setAttribute('data-print-url', `${contexto.urls.comprobante}/${venta.pedidoId}`);

        if (modalVenta) {
            modalVenta.show();
        }
    }

    async function registrarVenta() {
        if (estado.registrando) return;
        mostrarErrorVenta(null);

        const errorLocal = validarAntesDeRegistrar();
        if (errorLocal) {
            mostrarErrorVenta(errorLocal);
            return;
        }

        const payload = {
            operacionId: estado.operacionId,
            clienteId: estado.cliente.clienteId,
            tipoComprobante: estado.tipoComprobante,
            detalles: estado.carrito.map(i => ({
                productoId: i.productoId,
                cantidad: i.cantidad
            })),
            pagos: estado.pagos.map(p => ({
                medioPagoId: p.medioPagoId,
                monto: parsearMonto(p.montoTexto),
                referencia: esMedioEfectivo(p.medioPagoId) ? null : p.referencia.trim()
            })),
            envio: el.chkConEnvio.checked
                ? {
                    puntoLlegada: el.envioPuntoLlegada.value.trim(),
                    modalidad: el.envioModalidad.value,
                    transportistaId: el.envioModalidad.value === 'PUBLICO' && el.envioTransportistaId.value
                        ? Number(el.envioTransportistaId.value)
                        : null,
                    fechaProgramada: el.envioFechaProgramada.value || null
                }
                : null
        };

        estado.registrando = true;
        actualizarBalanceYBoton();

        try {
            const resp = await fetch(contexto.urls.registrarVenta, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': csrfToken
                },
                body: JSON.stringify(payload)
            });

            const data = await resp.json().catch(() => ({}));
            if (!resp.ok || !data.venta) {
                mostrarErrorVenta(data.mensaje || 'No se pudo registrar la venta.');
                return;
            }

            reiniciarPosParaNuevaVenta(data.siguienteOperacionId);
            mostrarModalExito(data.venta);
        } catch {
            mostrarErrorVenta('Error de conexión al registrar la venta. Puedes reintentar sin riesgo de duplicado.');
        } finally {
            estado.registrando = false;
            actualizarBalanceYBoton();
        }
    }

    el.btnPagoExacto.addEventListener('click', () => {
        const { total } = calcularTotales();
        if (total <= 0) return;

        if (estado.pagos.length === 0) {
            estado.pagos.push(crearPagoInicial(null, total));
        } else if (estado.pagos.length === 1) {
            estado.pagos[0].montoTexto = total.toFixed(2);
        } else {
            const sumaOtros = redondear2(
                estado.pagos.slice(0, -1).reduce((acc, p) => acc + parsearMonto(p.montoTexto), 0)
            );
            const restante = redondear2(Math.max(0, total - sumaOtros));
            estado.pagos[estado.pagos.length - 1].montoTexto = restante > 0 ? restante.toFixed(2) : '';
        }

        mostrarErrorVenta(null);
        renderPagos();
    });

    el.btnAgregarPago.addEventListener('click', () => {
        const { total } = calcularTotales();
        const { totalRecibido } = calcularPagos();
        const restante = redondear2(Math.max(0, total - totalRecibido));

        const usadoIds = new Set(estado.pagos.map(p => Number(p.medioPagoId)));
        const sugerido = mediosPago.find(m => !usadoIds.has(Number(m.medioPagoId))) || obtenerMedioEfectivo();

        estado.pagos.push(crearPagoInicial(sugerido ? sugerido.medioPagoId : null, restante));
        mostrarErrorVenta(null);
        renderPagos();
    });

    el.chkConEnvio.addEventListener('change', () => {
        mostrarErrorVenta(null);
        actualizarSeccionEnvio();
        if (el.chkConEnvio.checked) {
            el.envioPuntoLlegada.focus();
        }
    });

    el.envioModalidad.addEventListener('change', () => {
        mostrarErrorVenta(null);
        actualizarSeccionEnvio();
    });

    el.btnRegistrarVenta.addEventListener('click', registrarVenta);

    el.btnNuevaVentaModal.addEventListener('click', () => {
        if (modalVenta) modalVenta.hide();
        if (el.inputBuscarProducto) el.inputBuscarProducto.focus();
    });

    pos.ui.actualizarResumen = actualizarBalanceYBoton;
    pos.ui.mostrarErrorVenta = mostrarErrorVenta;

    pos.ui.renderTipoComprobante();
    pos.ui.renderCliente();
    renderPagos();
    actualizarSeccionEnvio();
    pos.ui.renderCarrito();
})();
