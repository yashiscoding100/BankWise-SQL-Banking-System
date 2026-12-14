import { clearSession, escapeHtml, getEmployee, getToken } from "./api.js";

const NAV_ITEMS = [
    { href: "/dashboard.html", label: "Dashboard", icon: "◫", section: "Operations" },
    { href: "/customers.html", label: "Customers", icon: "◎", section: "Operations" },
    { href: "/accounts.html", label: "Accounts", icon: "▤", section: "Operations" },
    { href: "/transactions.html", label: "Transactions", icon: "⇄", section: "Operations" },
    { href: "/loans.html", label: "Loans", icon: "◈", section: "Operations" },
    { href: "/analytics.html", label: "SQL Analytics", icon: "∑", section: "Intelligence" },
    { href: "/suspicious.html", label: "Suspicious Activity", icon: "⚑", section: "Intelligence" },
    { href: "/settings.html", label: "Settings", icon: "⚙", section: "System" }
];

export function initAppShell(pageTitle) {
    const token = getToken();
    const emp = getEmployee();
    if (!token || !emp) {
        window.location.href = "/login.html";
        return null;
    }

    const currentPath = window.location.pathname;
    const sidebar = document.getElementById("sidebar");
    if (sidebar) {
        let html = `
            <div class="sidebar-brand">
                <div class="brand-mark">BW</div>
                <div class="brand-text">
                    <h1>BANKWISE</h1>
                    <span>Operations &amp; SQL Analytics</span>
                </div>
            </div>
            <nav class="sidebar-nav">
        `;

        let lastSection = "";
        for (const item of NAV_ITEMS) {
            if (item.section !== lastSection) {
                html += `<div class="nav-section-label">${item.section}</div>`;
                lastSection = item.section;
            }
            const isActive = currentPath.endsWith(item.href) ? "active" : "";
            html += `
                <a class="nav-link ${isActive}" href="${item.href}">
                    <span class="nav-icon">${item.icon}</span>
                    <span>${item.label}</span>
                </a>
            `;
        }

        html += `
            </nav>
            <div class="sidebar-footer">
                <div>MySQL 8+ • Explicit SQL</div>
                <div>Synthetic Simulation Portal</div>
            </div>
        `;
        sidebar.innerHTML = html;
    }

    const topbar = document.getElementById("topbar");
    if (topbar) {
        topbar.innerHTML = `
            <div class="topbar-left">
                <button class="menu-toggle" id="menuToggleBtn" type="button">☰</button>
                <h2 class="page-title">${escapeHtml(pageTitle)}</h2>
            </div>
            <div class="topbar-right">
                <div class="user-pill">
                    <span class="user-name">${escapeHtml(emp.fullName)}</span>
                    <span class="role-badge">${escapeHtml(emp.role)}</span>
                </div>
                <button class="btn btn-outline btn-sm" id="logoutBtn" type="button">Sign Out</button>
            </div>
        `;

        document.getElementById("logoutBtn")?.addEventListener("click", () => {
            clearSession();
            window.location.href = "/login.html";
        });

        document.getElementById("menuToggleBtn")?.addEventListener("click", () => {
            document.getElementById("sidebar")?.classList.toggle("open");
        });
    }

    return emp;
}
