import { apiRequest, escapeHtml, formatCurrency, formatDateTime, statusBadge } from "./api.js";
import { initAppShell } from "./auth.js";

initAppShell("Operations Dashboard");

const charts = [];

async function loadDashboard() {
    const kpiGrid = document.getElementById("kpiGrid");
    const alertsWrap = document.getElementById("recentAlertsWrap");

    try {
        const data = await apiRequest("/dashboard/summary");
        const k = data.kpis;

        kpiGrid.innerHTML = `
            <div class="kpi-card">
                <div class="kpi-label">Active Customers</div>
                <div class="kpi-value">${Number(k.totalCustomers).toLocaleString()}</div>
                <div class="kpi-sub">Verified customer records</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Active Accounts</div>
                <div class="kpi-value">${Number(k.totalActiveAccounts).toLocaleString()}</div>
                <div class="kpi-sub">Savings, Current &amp; FD</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Total Deposits</div>
                <div class="kpi-value">${formatCurrency(k.totalDeposits)}</div>
                <div class="kpi-sub">Completed deposit inflows</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Total Withdrawals</div>
                <div class="kpi-value">${formatCurrency(k.totalWithdrawals)}</div>
                <div class="kpi-sub">Completed cash outflows</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Active Loan Book</div>
                <div class="kpi-value">${formatCurrency(k.totalLoanAmount)}</div>
                <div class="kpi-sub">Active &amp; defaulted principal</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Total Transactions</div>
                <div class="kpi-value">${Number(k.totalTransactions).toLocaleString()}</div>
                <div class="kpi-sub">All recorded ledger rows</div>
            </div>
            <div class="kpi-card">
                <div class="kpi-label">Pending Alerts</div>
                <div class="kpi-value" style="color:var(--danger);">${Number(k.pendingSuspiciousAlerts).toLocaleString()}</div>
                <div class="kpi-sub">Simulated monitoring queue</div>
            </div>
        `;

        renderCharts(data);
        renderAlerts(data.recentAlerts || []);
    } catch (err) {
        kpiGrid.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
        alertsWrap.innerHTML = "";
    }
}

function renderCharts(data) {
    charts.forEach(c => c.destroy());
    charts.length = 0;

    const months = data.monthlyCashFlow.map(m => m.monthLabel);
    const deposits = data.monthlyCashFlow.map(m => Number(m.totalDeposits));
    const withdrawals = data.monthlyCashFlow.map(m => Number(m.totalWithdrawals));
    const counts = data.monthlyCashFlow.map(m => Number(m.totalTransactions));

    charts.push(new Chart(document.getElementById("cashFlowChart"), {
        type: "bar",
        data: {
            labels: months,
            datasets: [
                { label: "Deposits", data: deposits, backgroundColor: "#1d4ed8", borderRadius: 4 },
                { label: "Withdrawals", data: withdrawals, backgroundColor: "#0b192c", borderRadius: 4 }
            ]
        },
        options: { responsive: true, maintainAspectRatio: false }
    }));

    charts.push(new Chart(document.getElementById("accountTypeChart"), {
        type: "doughnut",
        data: {
            labels: data.accountsByType.map(a => a.label),
            datasets: [{
                data: data.accountsByType.map(a => a.count),
                backgroundColor: ["#0b192c", "#2563eb", "#60a5fa"]
            }]
        },
        options: { responsive: true, maintainAspectRatio: false }
    }));

    charts.push(new Chart(document.getElementById("volumeChart"), {
        type: "line",
        data: {
            labels: months,
            datasets: [{
                label: "Transactions",
                data: counts,
                borderColor: "#2563eb",
                backgroundColor: "rgba(37, 99, 235, 0.12)",
                fill: true,
                tension: 0.3
            }]
        },
        options: { responsive: true, maintainAspectRatio: false }
    }));

    charts.push(new Chart(document.getElementById("loanTypeChart"), {
        type: "bar",
        data: {
            labels: data.loansByType.map(l => l.label),
            datasets: [{
                label: "Principal Amount",
                data: data.loansByType.map(l => Number(l.totalAmount)),
                backgroundColor: "#1b365d",
                borderRadius: 5
            }]
        },
        options: { responsive: true, maintainAspectRatio: false, indexAxis: "y" }
    }));
}

function renderAlerts(alerts) {
    const wrap = document.getElementById("recentAlertsWrap");
    if (!alerts.length) {
        wrap.innerHTML = `<div class="empty-state">No open monitoring alerts right now.</div>`;
        return;
    }

    wrap.innerHTML = `
        <table>
            <thead>
                <tr>
                    <th>Alert ID</th>
                    <th>Customer</th>
                    <th>Account</th>
                    <th class="num">Amount</th>
                    <th>Reason</th>
                    <th>Risk</th>
                    <th>Status</th>
                    <th>Detected</th>
                </tr>
            </thead>
            <tbody>
                ${alerts.map(a => `
                    <tr>
                        <td class="mono">#${a.alertId}</td>
                        <td>${escapeHtml(a.customerName)}</td>
                        <td class="mono">${escapeHtml(a.accountNumber)}</td>
                        <td class="num">${formatCurrency(a.transactionAmount)}</td>
                        <td>${escapeHtml(a.alertReason)}</td>
                        <td>${statusBadge(a.riskLevel)}</td>
                        <td>${statusBadge(a.investigationStatus)}</td>
                        <td>${formatDateTime(a.alertDate)}</td>
                    </tr>
                `).join("")}
            </tbody>
        </table>
    `;
}

loadDashboard();
