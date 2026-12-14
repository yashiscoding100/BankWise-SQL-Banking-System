import {
    apiRequest, escapeHtml, formatCurrency, formatDateTime, showToast, statusBadge
} from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("Transaction Management");
const canTransact = ["ADMIN", "MANAGER", "TELLER"].includes(emp?.role);
if (!canTransact) {
    document.getElementById("operationsCard").style.display = "none";
}

let activeOp = "deposit";
let activeAccounts = [];

async function loadActiveAccounts() {
    activeAccounts = await apiRequest("/accounts?status=ACTIVE&limit=450");
    const opts = activeAccounts.map(a =>
        `<option value="${a.accountId}">${escapeHtml(a.accountNumber)} — ${escapeHtml(a.customerName)} (${formatCurrency(a.currentBalance)})</option>`
    ).join("");
    document.getElementById("sourceAccountId").innerHTML = opts;
    document.getElementById("destAccountId").innerHTML = opts;
    if (activeAccounts.length > 1) {
        document.getElementById("destAccountId").selectedIndex = 1;
    }
}

document.querySelectorAll("#opTabs .pill-tab").forEach(tab => {
    tab.addEventListener("click", () => {
        document.querySelectorAll("#opTabs .pill-tab").forEach(t => t.classList.remove("active"));
        tab.classList.add("active");
        activeOp = tab.dataset.op;

        const destGroup = document.getElementById("destGroup");
        const sourceLabel = document.getElementById("sourceLabel");
        const submitBtn = document.getElementById("txSubmitBtn");

        if (activeOp === "transfer") {
            destGroup.style.display = "flex";
            sourceLabel.textContent = "Source Account (Debit)";
            submitBtn.textContent = "Execute Atomic Transfer";
        } else if (activeOp === "withdraw") {
            destGroup.style.display = "none";
            sourceLabel.textContent = "Account (Debit)";
            submitBtn.textContent = "Submit Withdrawal";
        } else {
            destGroup.style.display = "none";
            sourceLabel.textContent = "Account (Credit)";
            submitBtn.textContent = "Submit Deposit";
        }
        document.getElementById("txResultBox").style.display = "none";
    });
});

document.getElementById("txForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const resultBox = document.getElementById("txResultBox");
    const btn = document.getElementById("txSubmitBtn");
    btn.disabled = true;
    resultBox.style.display = "none";

    const sourceId = Number(document.getElementById("sourceAccountId").value);
    const destId = Number(document.getElementById("destAccountId").value);
    const amount = Number(document.getElementById("txAmount").value);
    const description = document.getElementById("txDescription").value.trim() || null;

    try {
        let res;
        if (activeOp === "transfer") {
            res = await apiRequest("/transactions/transfer", {
                method: "POST",
                body: JSON.stringify({
                    sourceAccountId: sourceId,
                    destinationAccountId: destId,
                    amount,
                    description
                })
            });
        } else {
            res = await apiRequest(`/transactions/${activeOp}`, {
                method: "POST",
                body: JSON.stringify({ accountId: sourceId, amount, description })
            });
        }

        resultBox.className = "notice-banner";
        resultBox.style.display = "block";
        resultBox.innerHTML = `
            <strong>${escapeHtml(res.message)}</strong><br>
            Reference: <span class="mono">${escapeHtml(res.referenceNumber)}</span> |
            Updated Source Balance: <strong>${formatCurrency(res.sourceNewBalance)}</strong>
            ${res.destinationNewBalance !== null && res.destinationNewBalance !== undefined
                ? ` | Updated Destination Balance: <strong>${formatCurrency(res.destinationNewBalance)}</strong>` : ""}
            ${res.suspiciousAlertGenerated
                ? `<br><span style="color:var(--danger);font-weight:600;">Simulated monitoring alert triggered and logged to Suspicious Activity.</span>` : ""}
        `;
        showToast(res.message, "success");
        await loadActiveAccounts();
        await loadTransactions();
    } catch (err) {
        resultBox.className = "error-state";
        resultBox.style.display = "block";
        resultBox.textContent = `Transaction Rolled Back / Rejected: ${err.message}`;
        showToast(err.message, "error");
    } finally {
        btn.disabled = false;
    }
});

async function loadTransactions() {
    const wrap = document.getElementById("txTableWrap");
    wrap.innerHTML = `<div class="loading-state">Loading transactions...</div>`;

    const params = new URLSearchParams();
    const s = document.getElementById("txSearch").value.trim();
    const t = document.getElementById("txTypeFilter").value;
    const st = document.getElementById("txStatusFilter").value;
    const sd = document.getElementById("txStartDate").value;
    const ed = document.getElementById("txEndDate").value;

    if (s) params.set("search", s);
    if (t) params.set("type", t);
    if (st) params.set("status", st);
    if (sd) params.set("startDate", sd);
    if (ed) params.set("endDate", ed);

    try {
        const rows = await apiRequest(`/transactions?${params.toString()}`);
        if (!rows.length) {
            wrap.innerHTML = `<div class="empty-state">No transactions matched your filters.</div>`;
            return;
        }
        wrap.innerHTML = `
            <table>
                <thead>
                    <tr>
                        <th>Date</th>
                        <th>Reference</th>
                        <th>Account</th>
                        <th>Customer</th>
                        <th>Type</th>
                        <th class="num">Amount</th>
                        <th>Description</th>
                        <th>Status</th>
                    </tr>
                </thead>
                <tbody>
                    ${rows.map(r => `
                        <tr>
                            <td>${formatDateTime(r.transactionDate)}</td>
                            <td class="mono">${escapeHtml(r.referenceNumber)}</td>
                            <td class="mono">${escapeHtml(r.accountNumber)}</td>
                            <td>${escapeHtml(r.customerName)}</td>
                            <td><span class="badge ${r.transactionType.includes("IN") || r.transactionType === "DEPOSIT" ? "badge-success" : "badge-info"}">${escapeHtml(r.transactionType)}</span></td>
                            <td class="num"><strong>${formatCurrency(r.amount)}</strong></td>
                            <td>${escapeHtml(r.description || "—")}</td>
                            <td>${statusBadge(r.transactionStatus)}</td>
                        </tr>
                    `).join("")}
                </tbody>
            </table>
        `;
    } catch (err) {
        wrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("txFilterBtn").addEventListener("click", loadTransactions);
document.getElementById("txTypeFilter").addEventListener("change", loadTransactions);
document.getElementById("txStatusFilter").addEventListener("change", loadTransactions);
document.getElementById("txSearch").addEventListener("keydown", (e) => {
    if (e.key === "Enter") loadTransactions();
});

if (canTransact) await loadActiveAccounts();
loadTransactions();
