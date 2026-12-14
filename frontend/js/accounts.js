import {
    apiRequest, escapeHtml, formatCurrency, formatDate, formatDateTime, showToast, statusBadge
} from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("Account Management");
const canCreate = ["ADMIN", "MANAGER", "TELLER"].includes(emp?.role);
const canChangeStatus = ["ADMIN", "MANAGER"].includes(emp?.role);
if (!canCreate) {
    document.getElementById("newAccountBtn").style.display = "none";
}

let meta = { branches: [], accountTypes: [] };

async function loadMeta() {
    meta = await apiRequest("/accounts/meta");
    const typeFilter = document.getElementById("typeFilter");
    const typeSelect = document.getElementById("acctTypeId");
    const branchSelect = document.getElementById("acctBranchId");

    for (const t of meta.accountTypes) {
        typeFilter.insertAdjacentHTML("beforeend", `<option value="${t.accountTypeId}">${escapeHtml(t.typeName)}</option>`);
        typeSelect.insertAdjacentHTML("beforeend",
            `<option value="${t.accountTypeId}">${escapeHtml(t.typeName)} (Min: ${formatCurrency(t.minimumBalance)}, ${t.interestRate}%)</option>`);
    }
    for (const b of meta.branches) {
        branchSelect.insertAdjacentHTML("beforeend",
            `<option value="${b.branchId}">${escapeHtml(b.branchName)} (${escapeHtml(b.branchCode)})</option>`);
    }
}

async function loadAccounts() {
    const wrap = document.getElementById("accountsTableWrap");
    wrap.innerHTML = `<div class="loading-state">Loading accounts...</div>`;

    const params = new URLSearchParams();
    const num = document.getElementById("accountSearch").value.trim();
    const typeId = document.getElementById("typeFilter").value;
    const status = document.getElementById("statusFilter").value;
    if (num) params.set("accountNumber", num);
    if (typeId) params.set("accountTypeId", typeId);
    if (status) params.set("status", status);

    try {
        const rows = await apiRequest(`/accounts?${params.toString()}`);
        if (!rows.length) {
            wrap.innerHTML = `<div class="empty-state">No accounts found matching filters.</div>`;
            return;
        }
        wrap.innerHTML = `
            <table>
                <thead>
                    <tr>
                        <th>ID</th>
                        <th>Account Number</th>
                        <th>Customer</th>
                        <th>Branch</th>
                        <th>Type</th>
                        <th class="num">Balance</th>
                        <th>Opened</th>
                        <th>Status</th>
                        <th>Actions</th>
                    </tr>
                </thead>
                <tbody>
                    ${rows.map(a => `
                        <tr>
                            <td class="mono">#${a.accountId}</td>
                            <td class="mono"><strong>${escapeHtml(a.accountNumber)}</strong></td>
                            <td>${escapeHtml(a.customerName)} <span class="mono" style="color:var(--text-muted);">(#${a.customerId})</span></td>
                            <td>${escapeHtml(a.branchName)}</td>
                            <td><span class="badge badge-info">${escapeHtml(a.accountType)}</span></td>
                            <td class="num"><strong>${formatCurrency(a.currentBalance)}</strong></td>
                            <td>${formatDate(a.openingDate)}</td>
                            <td>${statusBadge(a.accountStatus)}</td>
                            <td style="white-space:nowrap;">
                                <button class="btn btn-outline btn-sm" data-ledger="${a.accountId}">Ledger</button>
                                ${canChangeStatus ? `
                                    <select class="btn-sm" data-status-acct="${a.accountId}" style="padding:4px 6px;font-size:12px;">
                                        <option value="ACTIVE" ${a.accountStatus === "ACTIVE" ? "selected" : ""}>ACTIVE</option>
                                        <option value="FROZEN" ${a.accountStatus === "FROZEN" ? "selected" : ""}>FROZEN</option>
                                        <option value="CLOSED" ${a.accountStatus === "CLOSED" ? "selected" : ""}>CLOSED</option>
                                    </select>
                                ` : ""}
                            </td>
                        </tr>
                    `).join("")}
                </tbody>
            </table>
        `;

        wrap.querySelectorAll("[data-ledger]").forEach(btn =>
            btn.addEventListener("click", () => openLedger(Number(btn.dataset.ledger))));

        wrap.querySelectorAll("[data-status-acct]").forEach(sel =>
            sel.addEventListener("change", async () => {
                const id = Number(sel.dataset.statusAcct);
                try {
                    await apiRequest(`/accounts/${id}/status`, {
                        method: "PATCH",
                        body: JSON.stringify({ accountStatus: sel.value })
                    });
                    showToast(`Account #${id} status changed to ${sel.value}.`, "success");
                    loadAccounts();
                } catch (err) {
                    showToast(err.message, "error");
                    loadAccounts();
                }
            }));
    } catch (err) {
        wrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

const openModalEl = document.getElementById("openAccountModal");
document.getElementById("newAccountBtn").addEventListener("click", () => openModalEl.classList.add("open"));
document.getElementById("closeOpenModal").addEventListener("click", () => openModalEl.classList.remove("open"));
document.getElementById("cancelOpenModal").addEventListener("click", () => openModalEl.classList.remove("open"));

document.getElementById("openAccountForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const payload = {
        customerId: Number(document.getElementById("acctCustomerId").value),
        branchId: Number(document.getElementById("acctBranchId").value),
        accountTypeId: Number(document.getElementById("acctTypeId").value),
        initialDeposit: Number(document.getElementById("acctInitialDeposit").value),
        accountNumber: document.getElementById("acctNumberOptional").value.trim() || null
    };
    try {
        const created = await apiRequest("/accounts", { method: "POST", body: JSON.stringify(payload) });
        showToast(`Account ${created.accountNumber} opened.`, "success");
        openModalEl.classList.remove("open");
        document.getElementById("openAccountForm").reset();
        loadAccounts();
    } catch (err) {
        showToast(err.message, "error");
    }
});

const ledgerModal = document.getElementById("ledgerModal");
document.getElementById("closeLedgerModal").addEventListener("click", () => ledgerModal.classList.remove("open"));

async function openLedger(accountId) {
    const body = document.getElementById("ledgerBody");
    document.getElementById("ledgerTitle").textContent = `Account Ledger #${accountId}`;
    body.innerHTML = `<div class="loading-state">Loading account ledger...</div>`;
    ledgerModal.classList.add("open");

    try {
        const data = await apiRequest(`/accounts/${accountId}`);
        const a = data.account;
        const txns = data.transactions || [];
        body.innerHTML = `
            <div class="kpi-grid" style="margin-bottom:16px;">
                <div class="kpi-card">
                    <div class="kpi-label">Account Number</div>
                    <div class="mono" style="font-size:18px;font-weight:700;">${escapeHtml(a.accountNumber)}</div>
                    <div class="kpi-sub">${escapeHtml(a.accountType)} • ${escapeHtml(a.branchName)}</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Account Holder</div>
                    <div style="font-weight:700;">${escapeHtml(a.customerName)}</div>
                    <div class="kpi-sub">${statusBadge(a.accountStatus)}</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Current Balance</div>
                    <div class="kpi-value" style="font-size:20px;">${formatCurrency(a.currentBalance)}</div>
                    <div class="kpi-sub">Min required: ${formatCurrency(a.minimumBalance)}</div>
                </div>
            </div>
            ${txns.length ? `
                <div class="table-wrap">
                    <table>
                        <thead><tr><th>Date</th><th>Reference</th><th>Type</th><th class="num">Amount</th><th>Description</th><th>Status</th></tr></thead>
                        <tbody>
                            ${txns.map(t => `
                                <tr>
                                    <td>${formatDateTime(t.transactionDate)}</td>
                                    <td class="mono">${escapeHtml(t.referenceNumber)}</td>
                                    <td>${escapeHtml(t.transactionType)}</td>
                                    <td class="num">${formatCurrency(t.amount)}</td>
                                    <td>${escapeHtml(t.description || "—")}</td>
                                    <td>${statusBadge(t.transactionStatus)}</td>
                                </tr>
                            `).join("")}
                        </tbody>
                    </table>
                </div>` : `<div class="empty-state">No transactions recorded for this account yet.</div>`}
        `;
    } catch (err) {
        body.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("searchBtn").addEventListener("click", loadAccounts);
document.getElementById("typeFilter").addEventListener("change", loadAccounts);
document.getElementById("statusFilter").addEventListener("change", loadAccounts);
document.getElementById("accountSearch").addEventListener("keydown", (e) => {
    if (e.key === "Enter") loadAccounts();
});

await loadMeta();
loadAccounts();
