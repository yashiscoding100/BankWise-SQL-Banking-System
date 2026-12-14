// BANKWISE API Client (Fetch + JWT Bearer + Toast helpers)
const API_BASE = window.location.origin.startsWith("http")
    ? `${window.location.origin}/api`
    : "http://127.0.0.1:5080/api";

export function getToken() {
    return localStorage.getItem("bankwise_token");
}

export function getEmployee() {
    const raw = localStorage.getItem("bankwise_employee");
    try {
        return raw ? JSON.parse(raw) : null;
    } catch {
        return null;
    }
}

export function saveSession(loginResponse) {
    localStorage.setItem("bankwise_token", loginResponse.token);
    localStorage.setItem("bankwise_employee", JSON.stringify(loginResponse.employee));
}

export function clearSession() {
    localStorage.removeItem("bankwise_token");
    localStorage.removeItem("bankwise_employee");
}

export async function apiRequest(path, options = {}) {
    const token = getToken();
    const headers = {
        "Content-Type": "application/json",
        ...(options.headers || {})
    };
    if (token) {
        headers["Authorization"] = `Bearer ${token}`;
    }

    const response = await fetch(`${API_BASE}${path}`, {
        ...options,
        headers
    });

    if (response.status === 401) {
        clearSession();
        if (!window.location.pathname.endsWith("login.html")) {
            window.location.href = "/login.html";
        }
        throw new Error("Session expired. Please log in again.");
    }

    const text = await response.text();
    let payload = null;
    try {
        payload = text ? JSON.parse(text) : null;
    } catch {
        payload = text;
    }

    if (!response.ok) {
        const msg = payload?.error || payload?.title || `Request failed (${response.status})`;
        throw new Error(msg);
    }

    return payload;
}

export function formatCurrency(val) {
    const num = Number(val ?? 0);
    return new Intl.NumberFormat("en-IN", {
        style: "currency",
        currency: "INR",
        maximumFractionDigits: 2
    }).format(num);
}

export function formatDate(val) {
    if (!val) return "—";
    const d = new Date(val);
    if (Number.isNaN(d.getTime())) return String(val);
    return d.toLocaleDateString("en-IN", { year: "numeric", month: "short", day: "2-digit" });
}

export function formatDateTime(val) {
    if (!val) return "—";
    const d = new Date(val);
    if (Number.isNaN(d.getTime())) return String(val);
    return d.toLocaleString("en-IN", {
        year: "numeric", month: "short", day: "2-digit",
        hour: "2-digit", minute: "2-digit"
    });
}

export function statusBadge(status) {
    const s = String(status || "").toUpperCase();
    if (["ACTIVE", "COMPLETED", "RESOLVED", "LOW"].includes(s))
        return `<span class="badge badge-success">${escapeHtml(s)}</span>`;
    if (["PENDING", "UNDER_REVIEW", "FROZEN", "MEDIUM"].includes(s))
        return `<span class="badge badge-warning">${escapeHtml(s)}</span>`;
    if (["SUSPENDED", "FAILED", "DEFAULTED", "HIGH", "OPEN", "CLOSED"].includes(s))
        return `<span class="badge badge-danger">${escapeHtml(s)}</span>`;
    return `<span class="badge badge-neutral">${escapeHtml(s || "—")}</span>`;
}

export function escapeHtml(str) {
    return String(str ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

export function showToast(message, type = "info") {
    let container = document.querySelector(".toast-container");
    if (!container) {
        container = document.createElement("div");
        container.className = "toast-container";
        document.body.appendChild(container);
    }
    const toast = document.createElement("div");
    toast.className = `toast toast-${type}`;
    toast.textContent = message;
    container.appendChild(toast);
    setTimeout(() => toast.remove(), 4000);
}
