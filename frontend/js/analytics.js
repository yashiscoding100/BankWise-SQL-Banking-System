import { apiRequest, escapeHtml } from "./api.js";
import { initAppShell } from "./auth.js";

initAppShell("SQL Analytics");

let catalog = [];
let activeSection = "ALL";
let activeKey = null;
let chartInstance = null;

async function init() {
    const listEl = document.getElementById("queryList");
    try {
        catalog = await apiRequest("/analytics/catalog");
        renderCatalog();
        if (catalog.length) {
            await executeQuery(catalog[0].key);
        }
    } catch (err) {
        listEl.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

function renderCatalog() {
    const listEl = document.getElementById("queryList");
    const filtered = activeSection === "ALL"
        ? catalog
        : catalog.filter(q => q.section === activeSection);

    listEl.innerHTML = filtered.map(q => `
        <button type="button" class="query-item ${q.key === activeKey ? "active" : ""}" data-key="${escapeHtml(q.key)}">
            <div class="query-item-title">${escapeHtml(q.title)}</div>
            <div class="query-item-concept">${escapeHtml(q.sqlConcept)}</div>
        </button>
    `).join("");

    listEl.querySelectorAll(".query-item").forEach(btn => {
        btn.addEventListener("click", () => executeQuery(btn.dataset.key));
    });
}

async function executeQuery(key) {
    activeKey = key;
    renderCatalog();

    const outputWrap = document.getElementById("qOutputWrap");
    const metaStats = document.getElementById("qMetaStats");
    const chartCard = document.getElementById("qChartCard");
    outputWrap.innerHTML = `<div class="loading-state">Executing SQL query in MySQL...</div>`;
    chartCard.style.display = "none";

    try {
        const res = await apiRequest(`/analytics/run/${encodeURIComponent(key)}`);
        const m = res.metadata;

        document.getElementById("qTitle").textContent = m.title;
        document.getElementById("qQuestion").textContent = `Business Question: ${m.businessQuestion}`;
        document.getElementById("qBadges").innerHTML = `
            <span class="badge badge-info">${escapeHtml(m.section)}</span>
            <span class="badge badge-neutral">${escapeHtml(m.sqlConcept)}</span>
        `;
        document.getElementById("qDesc").textContent = m.description;
        document.getElementById("qSqlBox").textContent = m.sql;
        metaStats.textContent = `Returned ${res.rows.length} row(s) in ${res.executionMs} ms`;

        renderTable(res.columns, res.rows, outputWrap);
        tryRenderChart(res.columns, res.rows);
    } catch (err) {
        outputWrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
}

function renderTable(columns, rows, container) {
    if (!rows.length) {
        container.innerHTML = `<div class="empty-state">Query returned 0 rows.</div>`;
        return;
    }

    container.innerHTML = `
        <table>
            <thead>
                <tr>${columns.map(c => `<th>${escapeHtml(c)}</th>`).join("")}</tr>
            </thead>
            <tbody>
                ${rows.map(r => `
                    <tr>
                        ${columns.map(c => {
                            const val = r[c];
                            const formatted = val === null || val === undefined ? "NULL" : String(val);
                            return `<td class="${typeof val === "number" ? "num mono" : ""}">${escapeHtml(formatted)}</td>`;
                        }).join("")}
                    </tr>
                `).join("")}
            </tbody>
        </table>
    `;
}

function tryRenderChart(columns, rows) {
    if (chartInstance) {
        chartInstance.destroy();
        chartInstance = null;
    }
    const chartCard = document.getElementById("qChartCard");
    if (!rows.length || rows.length > 25 || columns.length < 2) {
        chartCard.style.display = "none";
        return;
    }

    const labelCol = columns.find(c => typeof rows[0][c] === "string");
    const numCol = columns.find(c => typeof rows[0][c] === "number" && !c.endsWith("_id"));
    if (!labelCol || !numCol) {
        chartCard.style.display = "none";
        return;
    }

    chartCard.style.display = "block";
    chartInstance = new Chart(document.getElementById("analyticsChart"), {
        type: "bar",
        data: {
            labels: rows.map(r => String(r[labelCol]).slice(0, 22)),
            datasets: [{
                label: numCol,
                data: rows.map(r => Number(r[numCol] ?? 0)),
                backgroundColor: "#2563eb",
                borderRadius: 4
            }]
        },
        options: { responsive: true, maintainAspectRatio: false }
    });
}

document.getElementById("runProcBtn").addEventListener("click", async () => {
    const outputWrap = document.getElementById("qOutputWrap");
    const metaStats = document.getElementById("qMetaStats");
    document.getElementById("qTitle").textContent = "Stored Procedure: CALL GetBranchAccountSummary(NULL)";
    document.getElementById("qQuestion").textContent = "Business Question: Summarize accounts and balances across every branch & product.";
    document.getElementById("qBadges").innerHTML = `<span class="badge badge-info">Stored Procedure</span>`;
    document.getElementById("qDesc").textContent = "Executes MySQL stored procedure GetBranchAccountSummary via Dapper CommandType.StoredProcedure.";
    document.getElementById("qSqlBox").textContent = "CALL GetBranchAccountSummary(NULL);";
    document.getElementById("qChartCard").style.display = "none";
    outputWrap.innerHTML = `<div class="loading-state">Calling stored procedure...</div>`;

    try {
        const rows = await apiRequest("/analytics/branch-procedure");
        const cols = rows.length ? Object.keys(rows[0]) : [];
        metaStats.textContent = `Stored procedure returned ${rows.length} row(s).`;
        renderTable(cols, rows, outputWrap);
    } catch (err) {
        outputWrap.innerHTML = `<div class="error-state">${escapeHtml(err.message)}</div>`;
    }
});

document.getElementById("reRunBtn").addEventListener("click", () => {
    if (activeKey) executeQuery(activeKey);
});

document.querySelectorAll("#sectionTabs .pill-tab").forEach(tab => {
    tab.addEventListener("click", () => {
        document.querySelectorAll("#sectionTabs .pill-tab").forEach(t => t.classList.remove("active"));
        tab.classList.add("active");
        activeSection = tab.dataset.section;
        renderCatalog();
    });
});

init();
