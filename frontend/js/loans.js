import {
    apiRequest, escapeHtml, formatCurrency, formatDate, formatDateTime, showToast, statusBadge
} from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("Loan Management");
const canWrite = ["ADMIN", "MANAGER", "TELLER"].includes(emp?.role);
if (!canWrite) {
    document.getElementById("newLoanBtn").style.display = "none";
}

async function loadBranches() {
    const meta = await apiRequest("/accounts/meta");
    const sel = document.getElementById("loanBranchId");
    sel.innerHTML = meta.branches.map(b =>
        `<option value="${b.branchId}">${escapeHtml(b.branchName)}</option>`
    ).join("");
}

async function loadLoans() {
    const wrap = document.getElementById("loansTableWrap");
    wrap.innerHTML = `<div class="loading-state">Loading loans...</div>`;

    const params = new URLSearchParams();
    const s = document.getElementById("loanSearch").value.trim();
    const lt = document.getElementById("loanTypeFilter").value;
    const st = document.getElementById("loanStatusFilter").value;
    if (s) params.set("search", s);
    if (lt) params.set("loanType", lt);
    if (st) params.set("status", st);

    try {
        const rows = await apiRequest(`/loans?${params.toString()}`);
        if (!rows.length) {
            wrap.innerHTML = `<div class="empty-state">No loans matched your filter criteria.</div>`;
            return;
        }
        wrap.innerHTML = `
            <table>
                <thead>
                    <tr>
                        <th>ID</th>
                        <th>Customer</th>
                        <th>Branch</th>
                        <th>Type</th>
                        <th class="num">Principal</th>
                        <th class="num">Rate</th>
                        <th class="num">Total Payable</th>
                        <th class="num">Paid</th>
                        <th class="num">Outstanding</th>
                        <th>Status</th>
                        <th>Action</th>
                    </tr>
                </thead>
                <tbody>
                    ${rows.map(l => `
                        <tr>
                            <td class="mono">#${l.loanId}</td>
                            <td><strong>${escapeHtml(l.customerName)}</strong></td>
                            <td>${escapeHtml(l.branchName)}</td>
                            <td><span class="badge badge-info">${escapeHtml(l.loanType)}</span></td>
                            <td class="num">${formatCurrency(l.principalAmount)}</td>
                            <td class="num">${l.interestRate}%</td>
                            <td class="num">${formatCurrency(l.totalPayable)}</td>
                            <td class="num">${formatCurrency(l.totalPaid)}</td>
                            <td class="num"><strong>${formatCurrency(l.outstandingBalance)}</strong></td>
                            <td>${statusBadge(l.loanStatus)}</td>
                            <td>
                                <button class="btn btn-outline btn-sm" data-loan="${l.loanId}">Details / Repay</button>
                            </td>
                        </tr>
                    `).join("")}
                </tbody>
            </table>
        `;

        wrap.querySelectorAll("[data-loan]").forEach(btn =>
            btn.addEventListener("click", () => openLoanDetail(Number(btn.dataset.loan))));
    } catch (err) {
        wrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

const newLoanModal = document.getElementById("newLoanModal");
document.getElementById("newLoanBtn").addEventListener("click", () => newLoanModal.classList.add("open"));
document.getElementById("closeLoanModal").addEventListener("click", () => newLoanModal.classList.remove("open"));
document.getElementById("cancelLoanModal").addEventListener("click", () => newLoanModal.classList.remove("open"));

document.getElementById("newLoanForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const payload = {
        customerId: Number(document.getElementById("loanCustomerId").value),
        branchId: Number(document.getElementById("loanBranchId").value),
        loanType: document.getElementById("loanType").value,
        principalAmount: Number(document.getElementById("loanPrincipal").value),
        interestRate: Number(document.getElementById("loanRate").value),
        tenureMonths: Number(document.getElementById("loanTenure").value)
    };
    try {
        const res = await apiRequest("/loans", { method: "POST", body: JSON.stringify(payload) });
        showToast(`Loan #${res.loan.loanId} registered.`, "success");
        newLoanModal.classList.remove("open");
        loadLoans();
    } catch (err) {
        showToast(err.message, "error");
    }
});

const detailModal = document.getElementById("loanDetailModal");
document.getElementById("closeLoanDetailModal").addEventListener("click", () => detailModal.classList.remove("open"));

async function openLoanDetail(loanId) {
    const body = document.getElementById("loanDetailBody");
    document.getElementById("loanDetailTitle").textContent = `Loan #${loanId} — Details & Repayment`;
    body.innerHTML = `<div class="loading-state">Loading loan details...</div>`;
    detailModal.classList.add("open");

    try {
        const data = await apiRequest(`/loans/${loanId}`);
        const l = data.loan;
        const pays = data.payments || [];
        const canRepay = canWrite && ["ACTIVE", "DEFAULTED"].includes(l.loanStatus) && l.outstandingBalance > 0;

        body.innerHTML = `
            <div class="kpi-grid" style="margin-bottom:16px;">
                <div class="kpi-card">
                    <div class="kpi-label">Borrower</div>
                    <div style="font-weight:700;">${escapeHtml(l.customerName)}</div>
                    <div class="kpi-sub">${escapeHtml(l.loanType)} • ${l.tenureMonths} mos @ ${l.interestRate}%</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Total Payable / Paid</div>
                    <div style="font-weight:700;">${formatCurrency(l.totalPayable)}</div>
                    <div class="kpi-sub">Paid: ${formatCurrency(l.totalPaid)} (${l.completedPayments} payments)</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Outstanding Balance</div>
                    <div class="kpi-value" style="font-size:20px;">${formatCurrency(l.outstandingBalance)}</div>
                    <div class="kpi-sub">Started ${formatDate(l.loanStartDate)} • ${statusBadge(l.loanStatus)}</div>
                </div>
            </div>

            ${canRepay ? `
                <form id="repayForm" class="card" style="padding:14px;background:#f8fafc;margin-bottom:16px;">
                    <div style="display:flex;gap:12px;align-items:end;flex-wrap:wrap;">
                        <div class="form-group" style="flex:1;min-width:180px;">
                            <label for="repayAmount">Record Repayment Amount (Max: ${formatCurrency(l.outstandingBalance)})</label>
                            <input type="number" id="repayAmount" step="0.01" min="1" max="${l.outstandingBalance}" required value="${Math.min(10000, l.outstandingBalance)}">
                        </div>
                        <button type="submit" class="btn btn-primary">Record Payment</button>
                    </div>
                </form>` : ""}

            <h4 style="margin:8px 0;">Repayment History</h4>
            ${pays.length ? `
                <div class="table-wrap">
                    <table>
                        <thead><tr><th>Payment ID</th><th>Date</th><th class="num">Amount</th><th>Status</th></tr></thead>
                        <tbody>
                            ${pays.map(p => `
                                <tr>
                                    <td class="mono">#${p.paymentId}</td>
                                    <td>${formatDateTime(p.paymentDate)}</td>
                                    <td class="num">${formatCurrency(p.paymentAmount)}</td>
                                    <td>${statusBadge(p.paymentStatus)}</td>
                                </tr>
                            `).join("")}
                        </tbody>
                    </table>
                </div>` : `<div class="empty-state" style="padding:14px;">No repayments recorded yet.</div>`}
        `;

        document.getElementById("repayForm")?.addEventListener("submit", async (e) => {
            e.preventDefault();
            const amount = Number(document.getElementById("repayAmount").value);
            try {
                await apiRequest(`/loans/${loanId}/payments`, {
                    method: "POST",
                    body: JSON.stringify({ paymentAmount: amount })
                });
                showToast("Repayment recorded successfully.", "success");
                await openLoanDetail(loanId);
                loadLoans();
            } catch (err) {
                showToast(err.message, "error");
            }
        });
    } catch (err) {
        body.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("loanFilterBtn").addEventListener("click", loadLoans);
document.getElementById("loanTypeFilter").addEventListener("change", loadLoans);
document.getElementById("loanStatusFilter").addEventListener("change", loadLoans);
document.getElementById("loanSearch").addEventListener("keydown", (e) => {
    if (e.key === "Enter") loadLoans();
});

await loadBranches();
loadLoans();
