import {
    apiRequest, escapeHtml, formatCurrency, formatDateTime, showToast, statusBadge
} from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("Suspicious Activity Monitoring");
const canManage = ["ADMIN", "MANAGER", "ANALYST"].includes(emp?.role);
if (!canManage) {
    document.getElementById("runScanBtn").style.display = "none";
}

async function loadAlerts() {
    const wrap = document.getElementById("alertsTableWrap");
    wrap.innerHTML = `<div class="loading-state">Loading alerts...</div>`;

    const params = new URLSearchParams();
    const risk = document.getElementById("riskFilter").value;
    const st = document.getElementById("alertStatusFilter").value;
    if (risk) params.set("riskLevel", risk);
    if (st) params.set("status", st);

    try {
        const rows = await apiRequest(`/suspicious?${params.toString()}`);
        if (!rows.length) {
            wrap.innerHTML = `<div class="empty-state">No alerts matched your filter criteria.</div>`;
            return;
        }
        wrap.innerHTML = `
            <table>
                <thead>
                    <tr>
                        <th>Alert</th>
                        <th>Customer</th>
                        <th>Account</th>
                        <th>Type</th>
                        <th class="num">Amount</th>
                        <th>Rule Triggered</th>
                        <th>Risk</th>
                        <th>Detected</th>
                        <th>Investigation</th>
                    </tr>
                </thead>
                <tbody>
                    ${rows.map(a => `
                        <tr>
                            <td class="mono">#${a.alertId}</td>
                            <td>${escapeHtml(a.customerName)}</td>
                            <td class="mono">${escapeHtml(a.accountNumber)}</td>
                            <td>${escapeHtml(a.transactionType)}</td>
                            <td class="num">${formatCurrency(a.transactionAmount)}</td>
                            <td>${escapeHtml(a.alertReason)}</td>
                            <td>${statusBadge(a.riskLevel)}</td>
                            <td>${formatDateTime(a.alertDate)}</td>
                            <td>
                                ${canManage ? `
                                    <select data-alert-id="${a.alertId}" style="padding:4px 6px;font-size:12px;">
                                        <option value="OPEN" ${a.investigationStatus === "OPEN" ? "selected" : ""}>OPEN</option>
                                        <option value="UNDER_REVIEW" ${a.investigationStatus === "UNDER_REVIEW" ? "selected" : ""}>UNDER_REVIEW</option>
                                        <option value="RESOLVED" ${a.investigationStatus === "RESOLVED" ? "selected" : ""}>RESOLVED</option>
                                        <option value="DISMISSED" ${a.investigationStatus === "DISMISSED" ? "selected" : ""}>DISMISSED</option>
                                    </select>
                                ` : statusBadge(a.investigationStatus)}
                            </td>
                        </tr>
                    `).join("")}
                </tbody>
            </table>
        `;

        wrap.querySelectorAll("[data-alert-id]").forEach(sel => {
            sel.addEventListener("change", async () => {
                const id = Number(sel.dataset.alertId);
                try {
                    await apiRequest(`/suspicious/${id}/status`, {
                        method: "PATCH",
                        body: JSON.stringify({ investigationStatus: sel.value })
                    });
                    showToast(`Alert #${id} marked as ${sel.value}.`, "success");
                } catch (err) {
                    showToast(err.message, "error");
                    loadAlerts();
                }
            });
        });
    } catch (err) {
        wrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("runScanBtn").addEventListener("click", async () => {
    const btn = document.getElementById("runScanBtn");
    btn.disabled = true;
    try {
        const res = await apiRequest("/suspicious/scan", { method: "POST" });
        showToast(res.message, "success");
        loadAlerts();
    } catch (err) {
        showToast(err.message, "error");
    } finally {
        btn.disabled = false;
    }
});

document.getElementById("alertFilterBtn").addEventListener("click", loadAlerts);
document.getElementById("riskFilter").addEventListener("change", loadAlerts);
document.getElementById("alertStatusFilter").addEventListener("change", loadAlerts);

loadAlerts();
