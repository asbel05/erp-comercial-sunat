(function () {
    'use strict';

    function activarToast(toastEl) {
        if (!toastEl || typeof bootstrap === 'undefined' || !bootstrap.Toast) return;

        const duracion = Math.max(1500, parseInt(toastEl.getAttribute('data-mv-duration') || '3000', 10));
        const barra = toastEl.querySelector('.mv-toast-progress-bar');
        if (barra) {
            barra.style.animationDuration = `${duracion}ms`;
        }

        const instancia = bootstrap.Toast.getOrCreateInstance(toastEl, { autohide: false });
        let restante = duracion;
        let inicio = Date.now();
        let temporizador = null;
        let cerrado = false;

        function iniciarTemporizador() {
            if (cerrado || restante <= 0) return;
            inicio = Date.now();
            toastEl.classList.remove('mv-toast-paused');
            temporizador = window.setTimeout(function () {
                instancia.hide();
            }, restante);
        }

        function pausarTemporizador() {
            if (cerrado || temporizador === null) return;
            window.clearTimeout(temporizador);
            temporizador = null;
            restante = Math.max(0, restante - (Date.now() - inicio));
            toastEl.classList.add('mv-toast-paused');
        }

        toastEl.addEventListener('mouseenter', pausarTemporizador);
        toastEl.addEventListener('focusin', pausarTemporizador);
        toastEl.addEventListener('mouseleave', iniciarTemporizador);
        toastEl.addEventListener('focusout', iniciarTemporizador);

        toastEl.addEventListener('hidden.bs.toast', function () {
            cerrado = true;
            if (temporizador !== null) {
                window.clearTimeout(temporizador);
                temporizador = null;
            }
            toastEl.remove();
        });

        instancia.show();
        iniciarTemporizador();
    }

    function mostrarToast(tipo, mensaje, titulo) {
        const stack = document.getElementById('mvToastStack');
        if (!stack || !mensaje) return;

        const variante = tipo === 'danger' ? 'danger' : (tipo === 'warning' ? 'warning' : 'success');
        const duracion = 3000;
        const tituloFinal = titulo || (variante === 'success' ? 'Operación completada' : 'Atención');
        const iconoClase = variante === 'success'
            ? 'bi-check-circle-fill'
            : (variante === 'danger' ? 'bi-x-circle-fill' : 'bi-exclamation-triangle-fill');

        const toastEl = document.createElement('div');
        toastEl.className = `toast mv-toast mv-toast-${variante}`;
        toastEl.setAttribute('role', variante === 'success' ? 'status' : 'alert');
        toastEl.setAttribute('aria-live', variante === 'success' ? 'polite' : 'assertive');
        toastEl.setAttribute('aria-atomic', 'true');
        toastEl.setAttribute('data-mv-toast', 'true');
        toastEl.setAttribute('data-mv-duration', String(duracion));

        const body = document.createElement('div');
        body.className = 'mv-toast-body';

        const iconWrap = document.createElement('div');
        iconWrap.className = 'mv-toast-icon';
        iconWrap.setAttribute('aria-hidden', 'true');
        const icon = document.createElement('i');
        icon.className = `bi ${iconoClase}`;
        iconWrap.appendChild(icon);

        const content = document.createElement('div');
        content.className = 'mv-toast-content';

        const titleEl = document.createElement('div');
        titleEl.className = 'mv-toast-title';
        titleEl.textContent = tituloFinal;

        const msgEl = document.createElement('div');
        msgEl.className = 'mv-toast-message';
        msgEl.textContent = mensaje;

        content.appendChild(titleEl);
        content.appendChild(msgEl);

        const closeBtn = document.createElement('button');
        closeBtn.type = 'button';
        closeBtn.className = 'btn-close mv-toast-close';
        closeBtn.setAttribute('data-bs-dismiss', 'toast');
        closeBtn.setAttribute('aria-label', 'Cerrar notificación');

        body.appendChild(iconWrap);
        body.appendChild(content);
        body.appendChild(closeBtn);

        const progress = document.createElement('div');
        progress.className = 'mv-toast-progress';
        progress.setAttribute('aria-hidden', 'true');
        const bar = document.createElement('span');
        bar.className = 'mv-toast-progress-bar';
        progress.appendChild(bar);

        toastEl.appendChild(body);
        toastEl.appendChild(progress);
        stack.appendChild(toastEl);

        activarToast(toastEl);
    }

    window.MiniVentasToast = {
        mostrar: mostrarToast,
        exito: function (mensaje, titulo) { mostrarToast('success', mensaje, titulo); },
        aviso: function (mensaje, titulo) { mostrarToast('warning', mensaje, titulo); },
        error: function (mensaje, titulo) { mostrarToast('danger', mensaje, titulo); }
    };

    document.addEventListener('DOMContentLoaded', function () {
        const sidebar = document.getElementById('sidebarNav');
        const overlay = document.getElementById('sidebarOverlay');
        const btnHamburger = document.getElementById('btnHamburger');

        document.querySelectorAll('.submenu-toggle').forEach(function (toggle) {
            toggle.addEventListener('click', function (e) {
                e.preventDefault();
                const parent = this.closest('.has-submenu');
                parent.classList.toggle('open');
            });
        });

        if (btnHamburger && sidebar && overlay) {
            function toggleSidebar() {
                sidebar.classList.toggle('sidebar-open');
                overlay.classList.toggle('sidebar-overlay-visible');
                btnHamburger.classList.toggle('hamburger-active');
            }

            function closeSidebar() {
                sidebar.classList.remove('sidebar-open');
                overlay.classList.remove('sidebar-overlay-visible');
                btnHamburger.classList.remove('hamburger-active');
            }

            btnHamburger.addEventListener('click', toggleSidebar);
            overlay.addEventListener('click', closeSidebar);

            document.addEventListener('keydown', function (e) {
                if (e.key === 'Escape' && sidebar.classList.contains('sidebar-open')) {
                    closeSidebar();
                }
            });
        }

        document.querySelectorAll('select[data-auto-submit="true"]').forEach(function (select) {
            select.addEventListener('change', function () {
                if (this.form) {
                    this.form.submit();
                }
            });
        });

        document.querySelectorAll('[data-mv-toast="true"]').forEach(activarToast);
    });
})();
