import { apiRequest, escapeHtml, showToast } from "./api.js";
import { initAppShell } from "./auth.js";

const emp = initAppShell("System Settings");

async function loadSettings() {
    const profileEl = document.getElementById("profileInfo");
    try {
        const me = await apiRequest("/auth/me");
        profileEl.innerHTML = `
            <p><strong>Full Name:</strong> ${escapeHtml(me.fullName)}</p>
            <p><strong>Username:</strong> <span class="mono">${escapeHtml(me.username)}</span></p>
            <p><strong>Email:</strong> ${escapeHtml(me.email)}</p>
            <p><strong>Role:</strong> <span class="role-badge">${escapeHtml(me.role)}</span></p>
        `;

        if (["ADMIN", "MANAGER"].includes(emp?.role)) {
            const staffCard = document.getElementById("staffCard");
            staffCard.style.display = "block";
            const staff = await apiRequest("/auth/employees");
            document.getElementById("staffTableWrap").innerHTML = `
                <table>
                    <thead><tr><th>ID</th><th>Full Name</th><th>Username</th><th>Email</th><th>Role</th></tr></thead>
                    <tbody>
                        ${staff.map(s => `
                            <tr>
                                <td class="mono">#${s.employeeId}</td>
                                <td>${escapeHtml(s.fullName)}</td>
                                <td class="mono">${escapeHtml(s.username)}</td>
                                <td>${escapeHtml(s.email)}</td>
                                <td><span class="role-badge">${escapeHtml(s.role)}</span></td>
                            </tr>
                        `).join("")}
                    </tbody>
                </table>
            `;
        }
    } catch (err) {
        profileEl.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

document.getElementById("pwdForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    try {
        const res = await apiRequest("/auth/change-password", {
            method: "POST",
            body: JSON.stringify({
                currentPassword: document.getElementById("curPwd").value,
                newPassword: document.getElementById("newPwd").value
            })
        });
        showToast(res.message, "success");
        document.getElementById("pwdForm").reset();
    } catch (err) {
        showToast(err.message, "error");
    }
});

loadSettings();
