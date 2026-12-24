import { apiDownloadFile, apiRequest, buildQueryString } from './api.js';
import {
    escapeHtml,
    renderEmpty,
    renderError,
    renderLoading,
    showToast
} from './utils.js';

const reportFilter = {
    dateFrom: '',
    dateTo: ''
};

let reportCharts = [];

function clearCharts() {
    reportCharts.forEach((c) => c.destroy());
    reportCharts = [];
}

export async function renderReportsPage(container) {
    clearCharts();
    container.innerHTML = renderLoading('Generating reports...');

    try {
        const qs = buildQueryString(reportFilter);
        const [byStatus, byPriority, byCategory, agentPerf] = await Promise.all([
            apiRequest(`/reports/tickets-by-status${qs}`),
            apiRequest(`/reports/tickets-by-priority${qs}`),
            apiRequest(`/reports/tickets-by-category${qs}`),
            apiRequest(`/reports/agent-performance${qs}`)
        ]);

        const totalFiltered = byStatus.reduce((acc, item) => acc + (item.ticketCount || 0), 0);

        container.innerHTML = `
            <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                <div>
                    <h3 class="h5 fw-bold mb-1">Analytics & Reports</h3>
                    <p class="text-muted small mb-0">Filter support metrics by date range and export CSV reports</p>
                </div>
                <button type="button" id="btnExportCsv" class="btn btn-success">
                    <i class="bi bi-file-earmark-spreadsheet me-1"></i>Export CSV
                </button>
            </div>

            <div class="mh-card p-3 mb-4">
                <form id="reportFilterForm" class="row g-2 align-items-end">
                    <div class="col-6 col-md-3">
                        <label class="form-label small text-muted mb-1">Date From</label>
                        <input type="date" id="repDateFrom" class="form-control form-control-sm" value="${escapeHtml(reportFilter.dateFrom)}">
                    </div>
                    <div class="col-6 col-md-3">
                        <label class="form-label small text-muted mb-1">Date To</label>
                        <input type="date" id="repDateTo" class="form-control form-control-sm" value="${escapeHtml(reportFilter.dateTo)}">
                    </div>
                    <div class="col-auto d-flex gap-2">
                        <button type="submit" class="btn btn-primary btn-sm px-3">Apply Range</button>
                        <button type="button" id="btnResetReportFilter" class="btn btn-outline-secondary btn-sm">Clear</button>
                    </div>
                    <div class="col-12 col-md-auto ms-md-auto small text-muted">
                        Matching tickets in range: <strong class="text-dark">${totalFiltered}</strong>
                    </div>
                </form>
            </div>

            <div class="row g-3 mb-4">
                <div class="col-12 col-md-4">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">Tickets by Status</h4>
                        <div class="chart-container"><canvas id="repStatusChart"></canvas></div>
                    </div>
                </div>
                <div class="col-12 col-md-4">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">Tickets by Priority</h4>
                        <div class="chart-container"><canvas id="repPriorityChart"></canvas></div>
                    </div>
                </div>
                <div class="col-12 col-md-4">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">Tickets by Category</h4>
                        <div class="chart-container"><canvas id="repCategoryChart"></canvas></div>
                    </div>
                </div>
            </div>

            <div class="mh-card overflow-hidden">
                <div class="px-3 py-3 border-bottom">
                    <h4 class="h6 fw-semibold mb-0">Agent Workload & Performance</h4>
                </div>
                <div class="table-responsive">
                    ${agentPerf.length === 0
                        ? renderEmpty('No agent data available')
                        : `
                            <table class="table table-hover mb-0">
                                <thead>
                                    <tr>
                                        <th>Agent</th>
                                        <th>Email</th>
                                        <th class="text-center">Total Assigned</th>
                                        <th class="text-center">Open</th>
                                        <th class="text-center">In Progress</th>
                                        <th class="text-center">Resolved</th>
                                        <th class="text-center">Closed</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    ${agentPerf.map((a) => `
                                        <tr>
                                            <td class="fw-semibold">${escapeHtml(a.agentName)}</td>
                                            <td class="small text-muted">${escapeHtml(a.agentEmail)}</td>
                                            <td class="text-center fw-bold">${a.totalAssigned}</td>
                                            <td class="text-center"><span class="badge badge-status-Open">${a.openCount}</span></td>
                                            <td class="text-center"><span class="badge badge-status-InProgress">${a.inProgressCount}</span></td>
                                            <td class="text-center"><span class="badge badge-status-Resolved">${a.resolvedCount}</span></td>
                                            <td class="text-center"><span class="badge badge-status-Closed">${a.closedCount}</span></td>
                                        </tr>
                                    `).join('')}
                                </tbody>
                            </table>
                        `}
                </div>
            </div>
        `;

        renderReportCharts(byStatus, byPriority, byCategory);

        document.getElementById('reportFilterForm').addEventListener('submit', (e) => {
            e.preventDefault();
            reportFilter.dateFrom = document.getElementById('repDateFrom').value;
            reportFilter.dateTo = document.getElementById('repDateTo').value;
            renderReportsPage(container);
        });

        document.getElementById('btnResetReportFilter').addEventListener('click', () => {
            reportFilter.dateFrom = '';
            reportFilter.dateTo = '';
            renderReportsPage(container);
        });

        document.getElementById('btnExportCsv').addEventListener('click', async () => {
            const btn = document.getElementById('btnExportCsv');
            btn.disabled = true;
            try {
                const exportQs = buildQueryString(reportFilter);
                await apiDownloadFile(`/reports/export-csv${exportQs}`, 'minihelpdesk-tickets.csv');
                showToast('CSV report exported.');
            } catch (error) {
                showToast(error.message || 'CSV export failed.', 'danger');
            } finally {
                btn.disabled = false;
            }
        });
    } catch (error) {
        container.innerHTML = renderError(error.message || 'Failed to load reports.');
    }
}

function renderReportCharts(byStatus, byPriority, byCategory) {
    if (typeof Chart === 'undefined') return;

    const statusCtx = document.getElementById('repStatusChart');
    if (statusCtx) {
        reportCharts.push(new Chart(statusCtx, {
            type: 'doughnut',
            data: {
                labels: byStatus.map((x) => x.label === 'InProgress' ? 'In Progress' : x.label),
                datasets: [{
                    data: byStatus.map((x) => x.ticketCount),
                    backgroundColor: ['#3b82f6', '#f59e0b', '#10b981', '#64748b']
                }]
            },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { position: 'bottom' } } }
        }));
    }

    const priorityCtx = document.getElementById('repPriorityChart');
    if (priorityCtx) {
        reportCharts.push(new Chart(priorityCtx, {
            type: 'bar',
            data: {
                labels: byPriority.map((x) => x.label),
                datasets: [{
                    label: 'Tickets',
                    data: byPriority.map((x) => x.ticketCount),
                    backgroundColor: ['#94a3b8', '#38bdf8', '#fb923c', '#ef4444'],
                    borderRadius: 6
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: { y: { beginAtZero: true, ticks: { precision: 0 } } }
            }
        }));
    }

    const categoryCtx = document.getElementById('repCategoryChart');
    if (categoryCtx) {
        reportCharts.push(new Chart(categoryCtx, {
            type: 'bar',
            data: {
                labels: byCategory.map((x) => x.label),
                datasets: [{
                    label: 'Tickets',
                    data: byCategory.map((x) => x.ticketCount),
                    backgroundColor: '#2563eb',
                    borderRadius: 6
                }]
            },
            options: {
                indexAxis: 'y',
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: { x: { beginAtZero: true, ticks: { precision: 0 } } }
            }
        }));
    }
}
