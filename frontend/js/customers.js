import {
    apiRequest, escapeHtml, formatCurrency, formatDate, formatDateTime, showToast, statusBadge
} from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("Customer Management");
const canWrite = ["ADMIN", "MANAGER", "TELLER"].includes(emp?.role);
if (!canWrite) {
    document.getElementById("newCustomerBtn").style.display = "none";
}

let currentRows = [];

async function loadCustomers() {
    const q = document.getElementById("searchInput").value.trim();
    const status = document.getElementById("statusFilter").value;
    const wrap = document.getElementById("customersTableWrap");
    wrap.innerHTML = `<div class="loading-state">Querying customers...</div>`;

    const params = new URLSearchParams();
    if (q) params.set("q", q);
    if (status) params.set("status", status);

    try {
        currentRows = await apiRequest(`/customers?${params.toString()}`);
        if (!currentRows.length) {
            wrap.innerHTML = `<div class="empty-state">No customers matched your search criteria.</div>`;
            return;
        }
        wrap.innerHTML = `
            <table>
                <thead>
                    <tr>
                        <th>ID</th>
                        <th>Customer Name</th>
                        <th>Email</th>
                        <th>City</th>
                        <th class="num">Accounts</th>
                        <th class="num">Total Balance</th>
                        <th>Status</th>
                        <th>Actions</th>
                    </tr>
                </thead>
                <tbody>
                    ${currentRows.map(c => `
                        <tr>
                            <td class="mono">#${c.customerId}</td>
                            <td><strong>${escapeHtml(c.firstName)} ${escapeHtml(c.lastName)}</strong><br>
                                <span style="font-size:12px;color:var(--text-muted);">${escapeHtml(c.phone)}</span></td>
                            <td>${escapeHtml(c.email)}</td>
                            <td>${escapeHtml(c.city)}</td>
                            <td class="num">${c.accountCount}</td>
                            <td class="num">${formatCurrency(c.totalBalance)}</td>
                            <td>${statusBadge(c.customerStatus)}</td>
                            <td style="white-space:nowrap;">
                                <button class="btn btn-outline btn-sm" data-profile="${c.customerId}">Profile</button>
                                ${canWrite ? `<button class="btn btn-outline btn-sm" data-edit="${c.customerId}">Edit</button>` : ""}
                            </td>
                        </tr>
                    `).join("")}
                </tbody>
            </table>
        `;

        wrap.querySelectorAll("[data-profile]").forEach(b =>
            b.addEventListener("click", () => openProfile(Number(b.dataset.profile))));
        wrap.querySelectorAll("[data-edit]").forEach(b =>
            b.addEventListener("click", () => openEditModal(Number(b.dataset.edit))));
    } catch (err) {
        wrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

const modal = document.getElementById("customerModal");
function openModal() { modal.classList.add("open"); }
function closeModal() { modal.classList.remove("open"); }

document.getElementById("newCustomerBtn").addEventListener("click", () => {
    document.getElementById("customerModalTitle").textContent = "Add New Customer";
    document.getElementById("editCustomerId").value = "";
    document.getElementById("customerForm").reset();
    document.getElementById("customerStatus").value = "ACTIVE";
    openModal();
});

function openEditModal(id) {
    const c = currentRows.find(r => r.customerId === id);
    if (!c) return;
    document.getElementById("customerModalTitle").textContent = `Edit Customer #${id}`;
    document.getElementById("editCustomerId").value = id;
    document.getElementById("firstName").value = c.firstName;
    document.getElementById("lastName").value = c.lastName;
    document.getElementById("email").value = c.email;
    document.getElementById("phone").value = c.phone;
    document.getElementById("dob").value = c.dateOfBirth.slice(0, 10);
    document.getElementById("city").value = c.city;
    document.getElementById("address").value = c.address;
    document.getElementById("customerStatus").value = c.customerStatus;
    openModal();
}

document.getElementById("closeCustomerModal").addEventListener("click", closeModal);
document.getElementById("cancelCustomerModal").addEventListener("click", closeModal);

document.getElementById("customerForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const id = document.getElementById("editCustomerId").value;
    const payload = {
        firstName: document.getElementById("firstName").value.trim(),
        lastName: document.getElementById("lastName").value.trim(),
        email: document.getElementById("email").value.trim(),
        phone: document.getElementById("phone").value.trim(),
        dateOfBirth: document.getElementById("dob").value,
        city: document.getElementById("city").value.trim(),
        address: document.getElementById("address").value.trim(),
        customerStatus: document.getElementById("customerStatus").value
    };

    try {
        if (id) {
            await apiRequest(`/customers/${id}`, { method: "PUT", body: JSON.stringify(payload) });
            showToast(`Customer #${id} updated.`, "success");
        } else {
            const created = await apiRequest("/customers", { method: "POST", body: JSON.stringify(payload) });
            showToast(`Customer #${created.customerId} created.`, "success");
        }
        closeModal();
        loadCustomers();
    } catch (err) {
        showToast(err.message, "error");
    }
});

const profileModal = document.getElementById("profileModal");
document.getElementById("closeProfileModal").addEventListener("click", () => profileModal.classList.remove("open"));

async function openProfile(id) {
    const body = document.getElementById("profileBody");
    document.getElementById("profileTitle").textContent = `Customer Profile #${id}`;
    body.innerHTML = `<div class="loading-state">Loading profile, accounts, and stored procedure ledger...</div>`;
    profileModal.classList.add("open");

    try {
        const data = await apiRequest(`/customers/${id}`);
        const c = data.customer;
        const accts = data.accounts || [];
        const txns = data.transactions || [];

        body.innerHTML = `
            <div class="kpi-grid" style="margin-bottom:16px;">
                <div class="kpi-card">
                    <div class="kpi-label">Customer</div>
                    <div style="font-weight:700;font-size:16px;">${escapeHtml(c.firstName)} ${escapeHtml(c.lastName)}</div>
                    <div class="kpi-sub">${escapeHtml(c.email)} • ${escapeHtml(c.phone)}</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Location &amp; Status</div>
                    <div>${escapeHtml(c.city)} ${statusBadge(c.customerStatus)}</div>
                    <div class="kpi-sub">${escapeHtml(c.address)}</div>
                </div>
                <div class="kpi-card">
                    <div class="kpi-label">Combined Balance</div>
                    <div class="kpi-value" style="font-size:20px;">${formatCurrency(c.totalBalance)}</div>
                    <div class="kpi-sub">DOB: ${formatDate(c.dateOfBirth)}</div>
                </div>
            </div>

            <h4 style="margin:12px 0 8px;">Customer Accounts (${accts.length})</h4>
            ${accts.length ? `
                <div class="table-wrap" style="margin-bottom:16px;">
                    <table>
                        <thead><tr><th>Account #</th><th>Type</th><th>Branch</th><th class="num">Balance</th><th>Opened</th><th>Status</th></tr></thead>
                        <tbody>
                            ${accts.map(a => `
                                <tr>
                                    <td class="mono">${escapeHtml(a.accountNumber)}</td>
                                    <td>${escapeHtml(a.accountType)}</td>
                                    <td>${escapeHtml(a.branchName)}</td>
                                    <td class="num">${formatCurrency(a.currentBalance)}</td>
                                    <td>${formatDate(a.openingDate)}</td>
                                    <td>${statusBadge(a.accountStatus)}</td>
                                </tr>
                            `).join("")}
                        </tbody>
                    </table>
                </div>` : `<div class="empty-state" style="padding:14px;">No accounts opened yet.</div>`}

            <h4 style="margin:12px 0 8px;">Transaction History (<span class="mono">CALL GetCustomerTransactionHistory(${id})</span>)</h4>
            ${txns.length ? `
                <div class="table-wrap">
                    <table>
                        <thead><tr><th>Date</th><th>Reference</th><th>Account</th><th>Type</th><th class="num">Amount</th><th>Status</th></tr></thead>
                        <tbody>
                            ${txns.slice(0, 25).map(t => `
                                <tr>
                                    <td>${formatDateTime(t.transaction_date)}</td>
                                    <td class="mono">${escapeHtml(t.reference_number)}</td>
                                    <td class="mono">${escapeHtml(t.account_number)}</td>
                                    <td>${escapeHtml(t.transaction_type)}</td>
                                    <td class="num">${formatCurrency(t.amount)}</td>
                                    <td>${statusBadge(t.transaction_status)}</td>
                                </tr>
                            `).join("")}
                        </tbody>
                    </table>
                </div>` : `<div class="empty-state" style="padding:14px;">No transactions recorded for this customer.</div>`}
        `;
    } catch (err) {
        body.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("searchBtn").addEventListener("click", loadCustomers);
document.getElementById("statusFilter").addEventListener("change", loadCustomers);
document.getElementById("searchInput").addEventListener("keydown", (e) => {
    if (e.key === "Enter") loadCustomers();
});

loadCustomers();
