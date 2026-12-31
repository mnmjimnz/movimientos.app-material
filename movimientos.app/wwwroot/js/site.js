// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

(function () {
    let toastTimer = null;

    function showBackupToast(message, isError) {
        const toast = document.getElementById("backupToast");
        const toastMessage = document.getElementById("backupToastMessage");
        if (!toast || !toastMessage) {
            return;
        }

        toast.classList.remove("d-none", "bg-success", "bg-danger");
        toast.classList.add(isError ? "bg-danger" : "bg-success");
        toastMessage.textContent = message;

        if (toastTimer) {
            clearTimeout(toastTimer);
        }

        toastTimer = setTimeout(function () {
            toast.classList.add("d-none");
        }, 5000);
    }

    function extractFileName(contentDisposition) {
        if (!contentDisposition) {
            return "backup_FinanzasDB.sql";
        }

        const utf8Match = contentDisposition.match(/filename\*=UTF-8''([^;]+)/i);
        if (utf8Match && utf8Match[1]) {
            return decodeURIComponent(utf8Match[1].trim());
        }

        const plainMatch = contentDisposition.match(/filename="?([^";]+)"?/i);
        if (plainMatch && plainMatch[1]) {
            return plainMatch[1].trim();
        }

        return "backup_FinanzasDB.sql";
    }

    async function triggerStartupBackup() {
        try {
            await fetch("/api/backup/startup", {
                method: "POST",
                keepalive: true
            });
        } catch (error) {
            console.warn("No se pudo iniciar el backup automático en segundo plano:", error);
        }
    }

    async function generarBackupManual() {
        const btn = document.getElementById("btnManualBackup");
        if (!btn) {
            return;
        }

        const originalHtml = btn.innerHTML;
        btn.disabled = true;
        btn.innerHTML = '<i class="fas fa-spinner fa-spin me-1"></i> Generando...';

        try {
            const response = await fetch("/api/backup/manual", {
                method: "POST"
            });

            if (!response.ok) {
                let errorMessage = "Error al generar el backup SQL.";
                try {
                    const errorData = await response.json();
                    if (errorData && errorData.message) {
                        errorMessage = errorData.message;
                    }
                } catch {
                    // Ignore non-JSON error body
                }
                showBackupToast(errorMessage, true);
                return;
            }

            const blob = await response.blob();
            const fileName = extractFileName(response.headers.get("Content-Disposition"));
            const downloadUrl = window.URL.createObjectURL(blob);

            const link = document.createElement("a");
            link.href = downloadUrl;
            link.download = fileName;
            document.body.appendChild(link);
            link.click();
            link.remove();
            window.URL.revokeObjectURL(downloadUrl);

            showBackupToast(`Backup generado: ${fileName}`, false);
        } catch (error) {
            console.error("Error en backup manual:", error);
            showBackupToast("No se pudo conectar con el servidor para generar el backup.", true);
        } finally {
            btn.disabled = false;
            btn.innerHTML = originalHtml;
        }
    }

    window.addEventListener("load", function () {
        // Inicia el backup en segundo plano una vez que la vista inicial ha terminado de cargar
        triggerStartupBackup();
    });

    document.addEventListener("DOMContentLoaded", function () {
        const btn = document.getElementById("btnManualBackup");
        if (btn) {
            btn.addEventListener("click", generarBackupManual);
        }

        const closeBtn = document.getElementById("backupToastClose");
        if (closeBtn) {
            closeBtn.addEventListener("click", function () {
                const toast = document.getElementById("backupToast");
                if (toast) {
                    toast.classList.add("d-none");
                }
            });
        }
    });
})();
