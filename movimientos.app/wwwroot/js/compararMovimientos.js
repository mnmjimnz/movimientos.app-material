(function () {
    const mesesNombres = [
        "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
        "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
    ];

    let modoActual = "mes";
    let ultimaRespuesta = null;

    let resumenChart = null;
    let evolucionChart = null;
    let categoriaChart = null;
    let metodoChart = null;

    function escapeHtml(text) {
        if (text === null || text === undefined) {
            return "";
        }
        return String(text)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function formatCurrency(value) {
        const num = Number(value) || 0;
        const sign = num < 0 ? "-" : "";
        return `${sign}$${Math.abs(num).toLocaleString("en-US", {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        })}`;
    }

    function formatSignedCurrency(value) {
        const num = Number(value) || 0;
        if (num > 0) return `+${formatCurrency(num)}`;
        return formatCurrency(num);
    }

    function formatPercent(percent) {
        if (percent === null || percent === undefined) {
            return "N/A";
        }
        const num = Number(percent);
        const prefix = num > 0 ? "+" : "";
        return `${prefix}${num.toFixed(2)}%`;
    }

    function getTipoLabel(tipo) {
        switch (tipo) {
            case 0: return { label: "Egreso", badge: "bg-danger" };
            case 1: return { label: "Ingreso", badge: "bg-success" };
            case 2: return { label: "Egreso Virtual", badge: "bg-warning text-dark" };
            case 3: return { label: "Ingreso Virtual", badge: "bg-info text-dark" };
            default: return { label: "Otro", badge: "bg-secondary" };
        }
    }

    function setModo(nuevoModo) {
        modoActual = nuevoModo === "anio" ? "anio" : "mes";
        const btnMes = document.getElementById("btnModoMes");
        const btnAnio = document.getElementById("btnModoAnio");

        if (modoActual === "mes") {
            btnMes.classList.add("btn-primary", "active");
            btnMes.classList.remove("btn-outline-primary");
            btnAnio.classList.add("btn-outline-primary");
            btnAnio.classList.remove("btn-primary", "active");
        } else {
            btnAnio.classList.add("btn-primary", "active");
            btnAnio.classList.remove("btn-outline-primary");
            btnMes.classList.add("btn-outline-primary");
            btnMes.classList.remove("btn-primary", "active");
        }

        document.querySelectorAll(".selector-mes-container").forEach(function (el) {
            el.classList.toggle("d-none", modoActual === "anio");
        });

        document.querySelectorAll(".selector-anio-container").forEach(function (el) {
            el.classList.toggle("col-5", modoActual === "mes");
            el.classList.toggle("col-12", modoActual === "anio");
        });
    }

    function populateMesSelects() {
        const now = new Date();
        const currentMonth = now.getMonth() + 1;
        const prevMonth = currentMonth === 1 ? 12 : currentMonth - 1;

        const mesASelect = document.getElementById("mesASelect");
        const mesBSelect = document.getElementById("mesBSelect");

        mesesNombres.forEach(function (nombre, idx) {
            const val = idx + 1;
            mesASelect.add(new Option(nombre, val));
            mesBSelect.add(new Option(nombre, val));
        });

        mesASelect.value = String(prevMonth);
        mesBSelect.value = String(currentMonth);
    }

    async function populateAnioSelects() {
        const now = new Date();
        const currentYear = now.getFullYear();
        const currentMonth = now.getMonth() + 1;
        let anios = [currentYear + 1, currentYear, currentYear - 1];

        try {
            const res = await fetch("/api/comparacion/anios");
            if (res.ok) {
                const data = await res.json();
                if (Array.isArray(data) && data.length > 0) {
                    anios = data;
                }
            }
        } catch (err) {
            console.warn("No se pudieron cargar los años disponibles:", err);
        }

        const anioASelect = document.getElementById("anioASelect");
        const anioBSelect = document.getElementById("anioBSelect");
        anioASelect.innerHTML = "";
        anioBSelect.innerHTML = "";

        anios.forEach(function (anio) {
            anioASelect.add(new Option(anio, anio));
            anioBSelect.add(new Option(anio, anio));
        });

        const defaultAnioA = currentMonth === 1 ? currentYear - 1 : currentYear;
        anioASelect.value = anios.includes(defaultAnioA) ? String(defaultAnioA) : String(anios[0]);
        anioBSelect.value = anios.includes(currentYear) ? String(currentYear) : String(anios[0]);
    }

    function showError(message) {
        const alertBox = document.getElementById("comparacionAlert");
        if (!message) {
            alertBox.classList.add("d-none");
            alertBox.textContent = "";
            return;
        }
        alertBox.textContent = message;
        alertBox.classList.remove("d-none");
    }

    async function cargarComparacion() {
        showError("");
        const btn = document.getElementById("btnComparar");
        const originalHtml = btn.innerHTML;
        btn.disabled = true;
        btn.innerHTML = '<i class="fas fa-spinner fa-spin me-1"></i> Comparando...';

        const anioA = document.getElementById("anioASelect").value;
        const anioB = document.getElementById("anioBSelect").value;
        const mesA = document.getElementById("mesASelect").value;
        const mesB = document.getElementById("mesBSelect").value;
        const alcance = document.getElementById("alcanceSelect").value;

        const params = new URLSearchParams({
            modo: modoActual,
            anioA: anioA,
            anioB: anioB,
            alcance: alcance
        });

        if (modoActual === "mes") {
            params.set("mesA", mesA);
            params.set("mesB", mesB);
        }

        try {
            const response = await fetch(`/api/comparacion?${params.toString()}`);
            if (!response.ok) {
                let errMsg = "No se pudo obtener la comparación de movimientos.";
                try {
                    const errBody = await response.json();
                    if (errBody && errBody.message) errMsg = errBody.message;
                } catch { /* ignore */ }
                showError(errMsg);
                return;
            }

            const data = await response.json();
            ultimaRespuesta = data;
            renderResultado(data);
        } catch (error) {
            console.error("Error al comparar movimientos:", error);
            showError("Error de conexión al consultar la comparación.");
        } finally {
            btn.disabled = false;
            btn.innerHTML = originalHtml;
        }
    }

    function renderResultado(data) {
        const pA = data.periodoA;
        const pB = data.periodoB;

        document.getElementById("badgePeriodoA").textContent = pA.etiqueta;
        document.getElementById("badgePeriodoB").textContent = pB.etiqueta;
        document.getElementById("tituloDetalleA").textContent = pA.etiqueta;
        document.getElementById("tituloDetalleB").textContent = pB.etiqueta;

        document.querySelectorAll(".label-p1").forEach(el => { el.textContent = `${pA.etiqueta}:`; });
        document.querySelectorAll(".label-p2").forEach(el => { el.textContent = `${pB.etiqueta}:`; });

        // KPIs
        renderKpi("kpiIngresosA", "kpiIngresosB", "kpiIngresosDiff", pA.ingresosReales, pB.ingresosReales, true);
        renderKpi("kpiEgresosA", "kpiEgresosB", "kpiEgresosDiff", pA.egresosReales, pB.egresosReales, false);
        renderKpi("kpiSaldoA", "kpiSaldoB", "kpiSaldoDiff", pA.saldoReal, pB.saldoReal, true);

        document.getElementById("kpiProyectadoA").textContent = formatCurrency(pA.saldoProyectado);
        document.getElementById("kpiProyectadoB").textContent = formatCurrency(pB.saldoProyectado);
        document.getElementById("kpiConteo").textContent = `${pA.cantidadMovimientos} / ${pB.cantidadMovimientos}`;

        // Gráficos
        renderResumenChart(data);
        renderEvolucionChart(data);
        renderGrupoChart("categoriaComparacionChart", categoriaChart, c => { categoriaChart = c; }, data.porCategoria, pA.etiqueta, pB.etiqueta, "Egresos");
        renderGrupoChart("metodoComparacionChart", metodoChart, c => { metodoChart = c; }, data.porMetodoPago, pA.etiqueta, pB.etiqueta, "Egresos");

        // Tablas
        renderTablaGrupos("tablaCategoriasContainer", "Categoría", data.porCategoria, pA.etiqueta, pB.etiqueta, true);
        renderTablaGrupos("tablaMetodosContainer", "Método de pago", data.porMetodoPago, pA.etiqueta, pB.etiqueta, false);
        renderTablaTemporal(data);

        // Detalle movimientos
        renderDetalleMovimientos();
    }

    function renderKpi(idA, idB, idDiff, valA, valB, positiveIsGood) {
        document.getElementById(idA).textContent = formatCurrency(valA);
        document.getElementById(idB).textContent = formatCurrency(valB);

        const diff = (Number(valB) || 0) - (Number(valA) || 0);
        const diffEl = document.getElementById(idDiff);
        diffEl.textContent = formatSignedCurrency(diff);
        diffEl.classList.remove("text-success", "text-danger", "text-muted");

        if (diff === 0) {
            diffEl.classList.add("text-muted");
        } else if ((diff > 0 && positiveIsGood) || (diff < 0 && !positiveIsGood)) {
            diffEl.classList.add("text-success");
        } else {
            diffEl.classList.add("text-danger");
        }
    }

    function getTotalsForScope(periodo, alcance) {
        if (alcance === "virtuales") {
            return {
                ingresos: periodo.ingresosVirtuales,
                egresos: periodo.egresosVirtuales,
                saldo: periodo.ingresosVirtuales - periodo.egresosVirtuales
            };
        }
        if (alcance === "todos") {
            const ing = periodo.ingresosReales + periodo.ingresosVirtuales;
            const egr = periodo.egresosReales + periodo.egresosVirtuales;
            return { ingresos: ing, egresos: egr, saldo: ing - egr };
        }
        return {
            ingresos: periodo.ingresosReales,
            egresos: periodo.egresosReales,
            saldo: periodo.saldoReal
        };
    }

    function renderResumenChart(data) {
        const ctx = document.getElementById("resumenComparacionChart").getContext("2d");
        if (resumenChart) resumenChart.destroy();

        const totA = getTotalsForScope(data.periodoA, data.alcance);
        const totB = getTotalsForScope(data.periodoB, data.alcance);

        resumenChart = new Chart(ctx, {
            type: "bar",
            data: {
                labels: ["Ingresos", "Egresos", "Saldo"],
                datasets: [
                    {
                        label: data.periodoA.etiqueta,
                        data: [totA.ingresos, totA.egresos, totA.saldo],
                        backgroundColor: "rgba(59, 130, 246, 0.8)"
                    },
                    {
                        label: data.periodoB.etiqueta,
                        data: [totB.ingresos, totB.egresos, totB.saldo],
                        backgroundColor: "rgba(46, 204, 113, 0.85)"
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: "bottom" } }
            }
        });
    }

    function renderEvolucionChart(data) {
        const ctx = document.getElementById("evolucionComparacionChart").getContext("2d");
        if (evolucionChart) evolucionChart.destroy();

        const metrica = document.getElementById("metricaEvolucionSelect").value;
        document.getElementById("tituloEvolucionChart").textContent =
            data.modo === "anio" ? "Evolución Mensual Comparativa" : "Evolución Diaria Comparativa";

        const labels = data.serieTemporal.map(s => s.etiqueta);
        const serieA = data.serieTemporal.map(s => metrica === "ingresos" ? s.ingresosA : metrica === "saldo" ? s.saldoA : s.egresosA);
        const serieB = data.serieTemporal.map(s => metrica === "ingresos" ? s.ingresosB : metrica === "saldo" ? s.saldoB : s.egresosB);

        evolucionChart = new Chart(ctx, {
            type: "line",
            data: {
                labels: labels,
                datasets: [
                    {
                        label: data.periodoA.etiqueta,
                        data: serieA,
                        borderColor: "#3b82f6",
                        backgroundColor: "rgba(59, 130, 246, 0.12)",
                        fill: true,
                        tension: 0.3
                    },
                    {
                        label: data.periodoB.etiqueta,
                        data: serieB,
                        borderColor: "#2ecc71",
                        backgroundColor: "rgba(46, 204, 113, 0.12)",
                        fill: true,
                        tension: 0.3
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: "bottom" } }
            }
        });
    }

    function renderGrupoChart(canvasId, existingChart, assignChart, items, labelA, labelB, metricLabel) {
        const ctx = document.getElementById(canvasId).getContext("2d");
        if (existingChart) existingChart.destroy();

        const topItems = (items || []).slice(0, 10);
        const newChart = new Chart(ctx, {
            type: "bar",
            data: {
                labels: topItems.map(i => i.nombre),
                datasets: [
                    {
                        label: `${metricLabel} - ${labelA}`,
                        data: topItems.map(i => i.egresosA),
                        backgroundColor: "rgba(59, 130, 246, 0.8)"
                    },
                    {
                        label: `${metricLabel} - ${labelB}`,
                        data: topItems.map(i => i.egresosB),
                        backgroundColor: "rgba(46, 204, 113, 0.85)"
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: "bottom" } }
            }
        });
        assignChart(newChart);
    }

    function renderTablaGrupos(containerId, colName, items, labelA, labelB, includeIngresos) {
        const container = document.getElementById(containerId);
        if (!items || items.length === 0) {
            container.innerHTML = '<p class="text-muted mb-0">No hay movimientos registrados para comparar en este alcance.</p>';
            return;
        }

        let headerCols = `<th>${escapeHtml(colName)}</th>`;
        if (includeIngresos) {
            headerCols += `
                <th class="text-end">Ingresos ${escapeHtml(labelA)}</th>
                <th class="text-end">Ingresos ${escapeHtml(labelB)}</th>
            `;
        }
        headerCols += `
            <th class="text-end">Egresos ${escapeHtml(labelA)}</th>
            <th class="text-end">Egresos ${escapeHtml(labelB)}</th>
            <th class="text-end">Dif. Egresos (P2 - P1)</th>
            <th class="text-end">Var. %</th>
        `;

        const rowsHtml = items.map(function (item) {
            const diffClass = item.diferenciaEgresos > 0 ? "text-danger" : item.diferenciaEgresos < 0 ? "text-success" : "text-muted";
            let cols = `<td class="fw-semibold">${escapeHtml(item.nombre)}</td>`;
            if (includeIngresos) {
                cols += `
                    <td class="text-end">${formatCurrency(item.ingresosA)}</td>
                    <td class="text-end">${formatCurrency(item.ingresosB)}</td>
                `;
            }
            cols += `
                <td class="text-end">${formatCurrency(item.egresosA)}</td>
                <td class="text-end">${formatCurrency(item.egresosB)}</td>
                <td class="text-end fw-bold ${diffClass}">${formatSignedCurrency(item.diferenciaEgresos)}</td>
                <td class="text-end ${diffClass}">${formatPercent(item.porcentajeEgresos)}</td>
            `;
            return `<tr>${cols}</tr>`;
        }).join("");

        container.innerHTML = `
            <table class="table table-sm table-hover align-middle mb-0">
                <thead class="table-light"><tr>${headerCols}</tr></thead>
                <tbody>${rowsHtml}</tbody>
            </table>
        `;
    }

    function renderTablaTemporal(data) {
        const container = document.getElementById("tablaTemporalContainer");
        const titulo = document.getElementById("tituloTablaTemporal");
        titulo.textContent = data.modo === "anio" ? "Comparación Mes a Mes" : "Comparación Día a Día (días con actividad)";

        const rows = data.modo === "anio"
            ? data.serieTemporal
            : data.serieTemporal.filter(s => s.ingresosA !== 0 || s.egresosA !== 0 || s.ingresosB !== 0 || s.egresosB !== 0);

        if (!rows || rows.length === 0) {
            container.innerHTML = '<p class="text-muted mb-0">No hay registros en la serie temporal para los períodos seleccionados.</p>';
            return;
        }

        const labelA = escapeHtml(data.periodoA.etiqueta);
        const labelB = escapeHtml(data.periodoB.etiqueta);

        const bodyHtml = rows.map(function (row) {
            const difSaldo = row.saldoB - row.saldoA;
            const difClass = difSaldo > 0 ? "text-success" : difSaldo < 0 ? "text-danger" : "text-muted";
            return `
                <tr>
                    <td class="fw-semibold">${escapeHtml(row.etiqueta)}</td>
                    <td class="text-end">${formatCurrency(row.ingresosA)}</td>
                    <td class="text-end">${formatCurrency(row.egresosA)}</td>
                    <td class="text-end fw-semibold">${formatCurrency(row.saldoA)}</td>
                    <td class="text-end">${formatCurrency(row.ingresosB)}</td>
                    <td class="text-end">${formatCurrency(row.egresosB)}</td>
                    <td class="text-end fw-semibold">${formatCurrency(row.saldoB)}</td>
                    <td class="text-end fw-bold ${difClass}">${formatSignedCurrency(difSaldo)}</td>
                </tr>
            `;
        }).join("");

        container.innerHTML = `
            <table class="table table-sm table-hover align-middle mb-0">
                <thead class="table-light">
                    <tr>
                        <th>Período</th>
                        <th class="text-end">Ing. ${labelA}</th>
                        <th class="text-end">Egr. ${labelA}</th>
                        <th class="text-end">Saldo ${labelA}</th>
                        <th class="text-end">Ing. ${labelB}</th>
                        <th class="text-end">Egr. ${labelB}</th>
                        <th class="text-end">Saldo ${labelB}</th>
                        <th class="text-end">Dif. Saldo</th>
                    </tr>
                </thead>
                <tbody>${bodyHtml}</tbody>
            </table>
        `;
    }

    function renderMovimientosList(containerId, movimientos, filtro) {
        const container = document.getElementById(containerId);
        const term = (filtro || "").trim().toLowerCase();

        const filtrados = (movimientos || []).filter(function (m) {
            if (!term) return true;
            const texto = `${m.descripcion || ""} ${m.categoriaNombre || ""} ${m.subcategoriaNombre || ""} ${m.metodoPagoNombre || ""}`.toLowerCase();
            return texto.includes(term);
        });

        if (filtrados.length === 0) {
            container.innerHTML = '<p class="text-muted small mb-0">Sin movimientos para mostrar.</p>';
            return;
        }

        const rowsHtml = filtrados.map(function (m) {
            const fecha = (m.fecha || "").split("T")[0];
            const tipoInfo = getTipoLabel(m.tipo);
            const categoriaTexto = m.subcategoriaNombre
                ? `${escapeHtml(m.categoriaNombre)} / ${escapeHtml(m.subcategoriaNombre)}`
                : escapeHtml(m.categoriaNombre);

            return `
                <tr>
                    <td class="small text-nowrap">${escapeHtml(fecha)}</td>
                    <td class="small">
                        <div class="fw-semibold">${escapeHtml(m.descripcion || "(Sin descripción)")}</div>
                        <div class="text-muted" style="font-size: 0.78rem;">${categoriaTexto} · ${escapeHtml(m.metodoPagoNombre)}</div>
                    </td>
                    <td><span class="badge ${tipoInfo.badge}">${tipoInfo.label}</span></td>
                    <td class="text-end fw-bold text-nowrap">${formatCurrency(m.monto)}</td>
                </tr>
            `;
        }).join("");

        container.innerHTML = `
            <table class="table table-sm table-hover align-middle mb-0">
                <thead class="table-light sticky-top">
                    <tr>
                        <th>Fecha</th>
                        <th>Detalle</th>
                        <th>Tipo</th>
                        <th class="text-end">Monto</th>
                    </tr>
                </thead>
                <tbody>${rowsHtml}</tbody>
            </table>
        `;
    }

    function renderDetalleMovimientos() {
        if (!ultimaRespuesta) return;
        const filtro = document.getElementById("filtroMovimientosInput").value;
        renderMovimientosList("detalleMovimientosA", ultimaRespuesta.movimientosA, filtro);
        renderMovimientosList("detalleMovimientosB", ultimaRespuesta.movimientosB, filtro);
    }

    document.addEventListener("DOMContentLoaded", async function () {
        populateMesSelects();
        await populateAnioSelects();
        setModo("mes");

        document.getElementById("btnModoMes").addEventListener("click", function () {
            setModo("mes");
            cargarComparacion();
        });

        document.getElementById("btnModoAnio").addEventListener("click", function () {
            setModo("anio");
            cargarComparacion();
        });

        document.getElementById("btnComparar").addEventListener("click", cargarComparacion);

        ["alcanceSelect", "mesASelect", "anioASelect", "mesBSelect", "anioBSelect"].forEach(function (id) {
            document.getElementById(id).addEventListener("change", cargarComparacion);
        });

        document.getElementById("metricaEvolucionSelect").addEventListener("change", function () {
            if (ultimaRespuesta) {
                renderEvolucionChart(ultimaRespuesta);
            }
        });

        document.getElementById("filtroMovimientosInput").addEventListener("input", renderDetalleMovimientos);

        await cargarComparacion();
    });
})();
