(function () {
    'use strict';

    const pos = window.MiniVentasPos;
    if (!pos) return;

    const { estado, contexto, redondear2, formatearSoles, formatearCantidad, etiquetaAfectacionIgv } = pos;

    const el = {
        searchWrapper: document.getElementById('posSearchWrapper'),
        inputBuscarProducto: document.getElementById('inputBuscarProducto'),
        btnLimpiarBusqueda: document.getElementById('btnLimpiarBusqueda'),
        autocompleteLista: document.getElementById('posAutocompleteLista'),
        alertaCatalogo: document.getElementById('posAlertaCatalogo'),
        cantidadItems: document.getElementById('posCantidadItems'),
        btnVaciarCarrito: document.getElementById('btnVaciarCarrito'),
        pedidoBody: document.getElementById('posPedidoBody')
    };

    const MIN_CARACTERES_BUSQUEDA = 3;

    let sugerencias = [];
    let indiceSugerencia = -1;
    let dropdownAbierto = false;
    let timerProductos = null;
    let solicitudActualId = 0;

    function mostrarAvisoMinimoCaracteres() {
        sugerencias = [];
        indiceSugerencia = -1;
        el.autocompleteLista.innerHTML = '';
        const aviso = document.createElement('div');
        aviso.className = 'text-center text-muted small py-3';
        aviso.textContent = `Escribe al menos ${MIN_CARACTERES_BUSQUEDA} caracteres para buscar productos.`;
        el.autocompleteLista.appendChild(aviso);
        abrirAutocomplete();
    }

    function mostrarAlertaCatalogo(mensaje) {
        if (!el.alertaCatalogo) return;
        if (!mensaje) {
            el.alertaCatalogo.textContent = '';
            el.alertaCatalogo.classList.add('d-none');
            return;
        }
        el.alertaCatalogo.textContent = mensaje;
        el.alertaCatalogo.classList.remove('d-none');
    }

    function obtenerDisponibilidadProducto(prod) {
        const controlaStock = prod.controlaStock !== false;
        const unidadMedida = prod.unidadMedida || 'NIU';
        if (!controlaStock) {
            return {
                controlaStock: false,
                unidadMedida,
                stockTienda: null,
                enCarrito: 0,
                disponibleRestante: null,
                agotado: false,
                limiteAlcanzado: false,
                seleccionable: true
            };
        }

        const stockTienda = Math.max(0, Number(prod.stockDisponible || 0));
        const existente = estado.carrito.find(i => i.productoId === prod.productoId);
        const enCarrito = existente ? Number(existente.cantidad || 0) : 0;
        const disponibleRestante = Math.max(0, Math.round((stockTienda - enCarrito + Number.EPSILON) * 1000) / 1000);
        const agotado = stockTienda <= 0;
        const limiteAlcanzado = !agotado && disponibleRestante <= 0;

        return {
            controlaStock: true,
            unidadMedida,
            stockTienda,
            enCarrito,
            disponibleRestante,
            agotado,
            limiteAlcanzado,
            seleccionable: !agotado && !limiteAlcanzado
        };
    }

    function abrirAutocomplete() {
        dropdownAbierto = true;
        el.autocompleteLista.classList.remove('d-none');
        el.inputBuscarProducto.setAttribute('aria-expanded', 'true');
    }

    function cerrarAutocomplete() {
        dropdownAbierto = false;
        indiceSugerencia = -1;
        el.autocompleteLista.classList.add('d-none');
        el.inputBuscarProducto.setAttribute('aria-expanded', 'false');
    }

    function actualizarSugerenciaActiva() {
        const nodos = el.autocompleteLista.querySelectorAll('.pos-autocomplete-item');
        nodos.forEach((nodo, idx) => {
            const activo = idx === indiceSugerencia;
            nodo.classList.toggle('is-active', activo);
            if (activo) {
                nodo.scrollIntoView({ block: 'nearest' });
            }
        });
    }

    function crearBadgeStockSugerencia(disp) {
        const badge = document.createElement('span');
        if (!disp.controlaStock) {
            badge.className = 'badge bg-info flex-shrink-0';
            badge.textContent = 'Servicio';
            return badge;
        }
        if (disp.agotado) {
            badge.className = 'badge bg-danger flex-shrink-0';
            badge.textContent = 'Agotado';
            return badge;
        }
        if (disp.limiteAlcanzado) {
            badge.className = 'badge bg-warning flex-shrink-0';
            badge.textContent = 'Tope en carrito';
            return badge;
        }
        badge.className = (disp.disponibleRestante <= 5 ? 'badge bg-warning' : 'badge bg-secondary') + ' mv-tabular flex-shrink-0';
        badge.textContent = `Stock: ${formatearCantidad(disp.disponibleRestante)} ${disp.unidadMedida}`;
        return badge;
    }

    function renderSugerencias(productos) {
        el.autocompleteLista.innerHTML = '';

        if (!productos || productos.length === 0) {
            indiceSugerencia = -1;
            const vacio = document.createElement('div');
            vacio.className = 'text-center text-muted small py-3';
            vacio.textContent = 'No se encontraron productos activos con ese criterio.';
            el.autocompleteLista.appendChild(vacio);
            abrirAutocomplete();
            return;
        }

        const primerSeleccionable = productos.findIndex(p => obtenerDisponibilidadProducto(p).seleccionable);
        indiceSugerencia = primerSeleccionable >= 0 ? primerSeleccionable : 0;

        productos.forEach((prod, idx) => {
            const disp = obtenerDisponibilidadProducto(prod);
            const item = document.createElement('button');
            item.type = 'button';
            item.className = 'pos-autocomplete-item'
                + (idx === indiceSugerencia ? ' is-active' : '')
                + (!disp.seleccionable ? ' is-disabled' : '');
            item.setAttribute('role', 'option');
            if (!disp.seleccionable) {
                item.setAttribute('aria-disabled', 'true');
            }

            item.addEventListener('mouseenter', () => {
                indiceSugerencia = idx;
                actualizarSugerenciaActiva();
            });

            item.addEventListener('mousedown', (e) => {
                e.preventDefault();
                agregarAlCarrito(prod);
            });

            const izq = document.createElement('div');
            izq.className = 'd-flex align-items-center gap-2 min-w-0';

            const sku = document.createElement('span');
            sku.className = 'badge bg-primary flex-shrink-0';
            sku.textContent = prod.sku;

            const bloqueTexto = document.createElement('div');
            bloqueTexto.className = 'min-w-0';

            const nombre = document.createElement('div');
            nombre.className = 'fw-medium small text-truncate';
            nombre.textContent = prod.nombre;
            bloqueTexto.appendChild(nombre);

            const metaPartes = [];
            if (prod.marca) metaPartes.push(prod.marca);
            if (prod.codigoBarras) metaPartes.push(prod.codigoBarras);
            if (prod.tipoAfectacionIgv && prod.tipoAfectacionIgv !== '10') {
                metaPartes.push(etiquetaAfectacionIgv(prod.tipoAfectacionIgv));
            }
            if (metaPartes.length > 0) {
                const meta = document.createElement('div');
                meta.className = 'pos-autocomplete-meta text-truncate';
                meta.textContent = metaPartes.join(' · ');
                bloqueTexto.appendChild(meta);
            }

            izq.appendChild(sku);
            izq.appendChild(bloqueTexto);

            const der = document.createElement('div');
            der.className = 'd-flex align-items-center gap-2 flex-shrink-0';

            der.appendChild(crearBadgeStockSugerencia(disp));

            const precio = document.createElement('span');
            precio.className = 'pos-autocomplete-precio';
            precio.textContent = formatearSoles(prod.precioVenta);
            der.appendChild(precio);

            if (disp.seleccionable) {
                const chipAdd = document.createElement('span');
                chipAdd.className = 'badge bg-success';
                chipAdd.textContent = '+ Agregar';
                der.appendChild(chipAdd);
            }

            item.appendChild(izq);
            item.appendChild(der);
            el.autocompleteLista.appendChild(item);
        });

        abrirAutocomplete();
    }

    async function buscarSugerencias(termino, autoAgregarExacto) {
        const q = (termino || '').trim();
        el.btnLimpiarBusqueda.classList.toggle('d-none', q.length === 0);

        if (q.length === 0) {
            sugerencias = [];
            cerrarAutocomplete();
            return;
        }

        if (q.length < MIN_CARACTERES_BUSQUEDA) {
            solicitudActualId++;
            mostrarAvisoMinimoCaracteres();
            return;
        }

        const solicitudId = ++solicitudActualId;
        try {
            const url = new URL(contexto.urls.buscarProductos, window.location.origin);
            url.searchParams.set('termino', q);

            const resp = await fetch(url, { headers: { Accept: 'application/json' } });
            if (!resp.ok) throw new Error('Error consultando productos');

            const data = await resp.json();
            if (solicitudId !== solicitudActualId) return;
            if (el.inputBuscarProducto.value.trim().length < MIN_CARACTERES_BUSQUEDA) return;

            sugerencias = Array.isArray(data) ? data : [];

            if (autoAgregarExacto && sugerencias.length > 0) {
                const qUpper = q.toUpperCase();
                const primero = sugerencias[0];
                const coincideCodigo = (primero.codigoBarras && primero.codigoBarras.toUpperCase() === qUpper)
                    || (primero.sku && primero.sku.toUpperCase() === qUpper);
                if (coincideCodigo || sugerencias.length === 1) {
                    agregarAlCarrito(primero);
                    return;
                }
            }

            renderSugerencias(sugerencias);
        } catch {
            if (solicitudId !== solicitudActualId) return;
            sugerencias = [];
            el.autocompleteLista.innerHTML = '<div class="text-center text-danger small py-3">No se pudo consultar el catálogo.</div>';
            abrirAutocomplete();
        }
    }

    function crearStepperCantidad(item) {
        const stepper = document.createElement('div');
        stepper.className = 'pos-stepper';

        const btnMenos = document.createElement('button');
        btnMenos.type = 'button';
        btnMenos.setAttribute('aria-label', 'Disminuir cantidad');
        btnMenos.textContent = '−';
        btnMenos.addEventListener('click', () => cambiarCantidad(item.productoId, item.cantidad - 1));

        const inputCant = document.createElement('input');
        inputCant.type = 'number';
        inputCant.min = '1';
        inputCant.step = '1';
        if (item.controlaStock && item.stockDisponible !== null) {
            inputCant.max = String(item.stockDisponible);
        }
        inputCant.value = formatearCantidad(item.cantidad);
        inputCant.setAttribute('aria-label', 'Cantidad');
        inputCant.addEventListener('change', () => {
            const parsed = parseFloat(inputCant.value);
            if (Number.isNaN(parsed) || parsed <= 0) {
                eliminarDelCarrito(item.productoId);
            } else {
                cambiarCantidad(item.productoId, redondear2(parsed));
            }
        });

        const btnMas = document.createElement('button');
        btnMas.type = 'button';
        btnMas.setAttribute('aria-label', 'Aumentar cantidad');
        btnMas.textContent = '+';
        if (item.controlaStock && item.stockDisponible !== null && item.cantidad >= item.stockDisponible) {
            btnMas.disabled = true;
            btnMas.title = 'Stock máximo alcanzado';
        }
        btnMas.addEventListener('click', () => cambiarCantidad(item.productoId, item.cantidad + 1));

        stepper.appendChild(btnMenos);
        stepper.appendChild(inputCant);
        stepper.appendChild(btnMas);
        return stepper;
    }

    function renderCarrito() {
        const totalUnidades = estado.carrito.reduce((acc, i) => acc + i.cantidad, 0);
        const cantidadTexto = formatearCantidad(totalUnidades);
        el.cantidadItems.textContent = `${cantidadTexto} ${totalUnidades === 1 ? 'ítem' : 'ítems'}`;

        const estaVacio = estado.carrito.length === 0;
        el.btnVaciarCarrito.classList.toggle('d-none', estaVacio);
        el.pedidoBody.innerHTML = '';

        if (estaVacio) {
            const tr = document.createElement('tr');
            const td = document.createElement('td');
            td.colSpan = 6;
            td.className = 'text-center py-5 text-muted';
            td.innerHTML = '<i class="bi bi-cart3 fs-2 d-block mb-2"></i>Escribe arriba para buscar y agregar productos al pedido.';
            tr.appendChild(td);
            el.pedidoBody.appendChild(tr);
            pos.ui.actualizarResumen();
            return;
        }

        estado.carrito.forEach(item => {
            const tr = document.createElement('tr');

            const tdSku = document.createElement('td');
            tdSku.className = 'ps-3 text-nowrap';
            const badgeSku = document.createElement('span');
            badgeSku.className = 'badge bg-primary';
            badgeSku.textContent = item.sku;
            tdSku.appendChild(badgeSku);

            const tdNombre = document.createElement('td');
            const tituloProd = document.createElement('div');
            tituloProd.className = 'fw-medium';
            tituloProd.textContent = item.nombre;
            tdNombre.appendChild(tituloProd);

            const detalleProd = document.createElement('div');
            detalleProd.className = 'small text-muted mv-tabular';
            const sufijoAfectacion = item.tipoAfectacionIgv && item.tipoAfectacionIgv !== '10'
                ? ` · ${etiquetaAfectacionIgv(item.tipoAfectacionIgv)}`
                : '';
            if (!item.controlaStock) {
                detalleProd.textContent = `Servicio · ${item.unidadMedida}${sufijoAfectacion}`;
            } else {
                const enTope = item.stockDisponible !== null && item.cantidad >= item.stockDisponible;
                detalleProd.textContent = `${item.unidadMedida} · Stock tienda: ${formatearCantidad(item.stockDisponible)}${sufijoAfectacion}`;
                if (enTope) {
                    const marcaTope = document.createElement('span');
                    marcaTope.className = 'text-warning fw-semibold ms-1';
                    marcaTope.textContent = '· Tope';
                    detalleProd.appendChild(marcaTope);
                }
            }
            tdNombre.appendChild(detalleProd);

            const tdPrecio = document.createElement('td');
            tdPrecio.className = 'text-end text-muted text-nowrap mv-tabular';
            tdPrecio.textContent = formatearSoles(item.precioVenta);

            const tdCantidad = document.createElement('td');
            tdCantidad.className = 'text-center';
            tdCantidad.appendChild(crearStepperCantidad(item));

            const tdImporte = document.createElement('td');
            tdImporte.className = 'text-end fw-semibold text-nowrap mv-tabular';
            tdImporte.textContent = formatearSoles(redondear2(item.cantidad * item.precioVenta));

            const tdAccion = document.createElement('td');
            tdAccion.className = 'text-center';
            const btnQuitar = document.createElement('button');
            btnQuitar.type = 'button';
            btnQuitar.className = 'btn btn-sm btn-danger';
            btnQuitar.title = 'Quitar producto';
            btnQuitar.innerHTML = '<i class="bi bi-trash"></i>';
            btnQuitar.addEventListener('click', () => eliminarDelCarrito(item.productoId));
            tdAccion.appendChild(btnQuitar);

            tr.appendChild(tdSku);
            tr.appendChild(tdNombre);
            tr.appendChild(tdPrecio);
            tr.appendChild(tdCantidad);
            tr.appendChild(tdImporte);
            tr.appendChild(tdAccion);

            el.pedidoBody.appendChild(tr);
        });

        pos.ui.mostrarErrorVenta(null);
        pos.ui.actualizarResumen();
    }

    function agregarAlCarrito(producto) {
        const disp = obtenerDisponibilidadProducto(producto);

        if (disp.agotado) {
            mostrarAlertaCatalogo(`"${producto.nombre}" no tiene stock disponible en tu tienda.`);
            return;
        }

        if (disp.limiteAlcanzado) {
            mostrarAlertaCatalogo(`Ya agregaste todo el stock disponible (${formatearCantidad(disp.stockTienda)} ${disp.unidadMedida}) de "${producto.nombre}".`);
            return;
        }

        const existente = estado.carrito.find(i => i.productoId === producto.productoId);
        if (existente) {
            existente.unidadMedida = disp.unidadMedida;
            existente.tipoAfectacionIgv = producto.tipoAfectacionIgv || '10';
            existente.controlaStock = disp.controlaStock;
            existente.stockDisponible = disp.stockTienda;
            const siguienteCantidad = redondear2(existente.cantidad + 1);
            existente.cantidad = disp.controlaStock
                ? Math.min(disp.stockTienda, siguienteCantidad)
                : siguienteCantidad;
        } else {
            estado.carrito.push({
                productoId: producto.productoId,
                sku: producto.sku,
                nombre: producto.nombre,
                unidadMedida: disp.unidadMedida,
                tipoAfectacionIgv: producto.tipoAfectacionIgv || '10',
                precioVenta: Number(producto.precioVenta),
                controlaStock: disp.controlaStock,
                stockDisponible: disp.stockTienda,
                cantidad: disp.controlaStock ? Math.min(1, disp.stockTienda) : 1
            });
        }

        mostrarAlertaCatalogo(null);
        renderCarrito();
        sugerencias = [];
        cerrarAutocomplete();
        el.inputBuscarProducto.value = '';
        el.btnLimpiarBusqueda.classList.add('d-none');
        el.inputBuscarProducto.focus();
    }

    function cambiarCantidad(productoId, nuevaCantidad) {
        if (nuevaCantidad <= 0) {
            eliminarDelCarrito(productoId);
            return;
        }
        const item = estado.carrito.find(i => i.productoId === productoId);
        if (!item) return;

        if (item.controlaStock && item.stockDisponible !== null && nuevaCantidad > item.stockDisponible) {
            item.cantidad = item.stockDisponible;
            renderCarrito();
            mostrarAlertaCatalogo(`Stock máximo disponible en tienda para "${item.nombre}": ${formatearCantidad(item.stockDisponible)} ${item.unidadMedida}.`);
            return;
        }

        mostrarAlertaCatalogo(null);
        item.cantidad = nuevaCantidad;
        renderCarrito();
    }

    function eliminarDelCarrito(productoId) {
        estado.carrito = estado.carrito.filter(i => i.productoId !== productoId);
        mostrarAlertaCatalogo(null);
        renderCarrito();
    }

    el.inputBuscarProducto.addEventListener('focus', () => {
        const q = el.inputBuscarProducto.value.trim();
        if (q.length >= MIN_CARACTERES_BUSQUEDA && sugerencias.length > 0) {
            abrirAutocomplete();
        } else if (q.length > 0 && q.length < MIN_CARACTERES_BUSQUEDA) {
            mostrarAvisoMinimoCaracteres();
        }
    });

    el.inputBuscarProducto.addEventListener('input', () => {
        clearTimeout(timerProductos);
        mostrarAlertaCatalogo(null);
        const valor = el.inputBuscarProducto.value;
        const q = valor.trim();
        el.btnLimpiarBusqueda.classList.toggle('d-none', q.length === 0);

        if (q.length === 0) {
            solicitudActualId++;
            sugerencias = [];
            cerrarAutocomplete();
            return;
        }

        if (q.length < MIN_CARACTERES_BUSQUEDA) {
            solicitudActualId++;
            mostrarAvisoMinimoCaracteres();
            return;
        }

        timerProductos = setTimeout(() => buscarSugerencias(valor, false), 180);
    });

    el.inputBuscarProducto.addEventListener('keydown', (e) => {
        const q = el.inputBuscarProducto.value.trim();

        if (!dropdownAbierto) {
            if (e.key === 'ArrowDown' && q.length > 0) {
                e.preventDefault();
                if (q.length < MIN_CARACTERES_BUSQUEDA) {
                    mostrarAvisoMinimoCaracteres();
                } else {
                    buscarSugerencias(el.inputBuscarProducto.value, false);
                }
            } else if (e.key === 'Enter' && q.length > 0) {
                e.preventDefault();
                clearTimeout(timerProductos);
                if (q.length < MIN_CARACTERES_BUSQUEDA) {
                    mostrarAvisoMinimoCaracteres();
                } else {
                    buscarSugerencias(el.inputBuscarProducto.value, true);
                }
            }
            return;
        }

        if (e.key === 'ArrowDown') {
            e.preventDefault();
            if (sugerencias.length > 0) {
                indiceSugerencia = (indiceSugerencia + 1) % sugerencias.length;
                actualizarSugerenciaActiva();
            }
        } else if (e.key === 'ArrowUp') {
            e.preventDefault();
            if (sugerencias.length > 0) {
                indiceSugerencia = (indiceSugerencia - 1 + sugerencias.length) % sugerencias.length;
                actualizarSugerenciaActiva();
            }
        } else if (e.key === 'Enter') {
            e.preventDefault();
            if (q.length < MIN_CARACTERES_BUSQUEDA) {
                mostrarAvisoMinimoCaracteres();
            } else if (indiceSugerencia >= 0 && sugerencias[indiceSugerencia]) {
                agregarAlCarrito(sugerencias[indiceSugerencia]);
            }
        } else if (e.key === 'Escape') {
            cerrarAutocomplete();
        }
    });

    document.addEventListener('click', (e) => {
        if (!el.searchWrapper.contains(e.target)) {
            cerrarAutocomplete();
        }
    });

    el.btnLimpiarBusqueda.addEventListener('click', () => {
        clearTimeout(timerProductos);
        solicitudActualId++;
        el.inputBuscarProducto.value = '';
        el.btnLimpiarBusqueda.classList.add('d-none');
        sugerencias = [];
        mostrarAlertaCatalogo(null);
        cerrarAutocomplete();
        el.inputBuscarProducto.focus();
    });

    el.btnVaciarCarrito.addEventListener('click', () => {
        estado.carrito = [];
        mostrarAlertaCatalogo(null);
        renderCarrito();
        el.inputBuscarProducto.focus();
    });

    pos.ui.renderCarrito = renderCarrito;
    pos.ui.mostrarAlertaCatalogo = mostrarAlertaCatalogo;
})();
