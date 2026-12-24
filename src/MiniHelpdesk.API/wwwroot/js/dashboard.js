import { apiRequest } from './api.js';
import { getCurrentUser } from './auth.js';
import {
    escapeHtml,
    formatDateShort,
    priorityBadge,
    renderEmpty,
    renderError,
    renderLoading,
    showToast,
    slaBadge,
    statusBadge
} from './utils.js';

let activeCharts = [];

function destroyCharts() {
    activeCharts.forEach((c) => c.destroy());
    activeCharts = [];
}

export async function renderDashboard(container) {
    destroyCharts();
    container.innerHTML = renderLoading('Loading dashboard metrics...');

    try {
        const [summary, charts, recentTickets] = await Promise.all([
            apiRequest('/dashboard/summary'),
            apiRequest('/dashboard/charts'),
            apiRequest('/tickets?pageNumber=1&pageSize=6&sortBy=createdAt&sortDir=desc')
        ]);

        const user = getCurrentUser();
        const kpiCards = [
            { label: 'Total Tickets', value: summary.totalTickets, icon: 'bi-ticket-perforated', bg: '#dbeafe', color: '#1d4ed8' },
            { label: 'Open', value: summary.openTickets, icon: 'bi-folder2-open', bg: '#e0f2fe', color: '#0369a1' },
            { label: 'In Progress', value: summary.inProgressTickets, icon: 'bi-hourglass-split', bg: '#fef3c7', color: '#b45309' },
            { label: 'Resolved', value: summary.resolvedTickets, icon: 'bi-check-circle', bg: '#d1fae5', color: '#047857' },
            { label: 'Closed', value: summary.closedTickets, icon: 'bi-archive', bg: '#e2e8f0', color: '#475569' },
            { label: 'High / Urgent', value: summary.highPriorityTickets, icon: 'bi-exclamation-octagon', bg: '#ffedd5', color: '#c2410c' },
            { label: 'SLA Overdue', value: summary.overdueTickets, icon: 'bi-alarm', bg: '#fee2e2', color: '#b91c1c' },
            { label: 'Last 7 Days', value: summary.ticketsLast7Days, icon: 'bi-calendar-week', bg: '#ede9fe', color: '#6d28d9' }
        ];

        container.innerHTML = `
            <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-4">
                <div>
                    <h3 class="h5 fw-bold mb-1">Overview</h3>
                    <p class="text-muted small mb-0">Live support queue &amp; SLA metrics from SQL Server</p>
                </div>
                <div class="d-flex gap-2">
                    ${user?.role === 'Admin' ? `
                        <button type="button" id="btnRunSlaSweep" class="btn btn-outline-danger btn-sm px-3">
                            <i class="bi bi-bell me-1"></i>Run SLA Escalation Check
                        </button>
                    ` : ''}
                    <a href="#/tickets" class="btn btn-primary btn-sm px-3">
                        <i class="bi bi-ticket-detailed me-1"></i>View All Tickets
                    </a>
                </div>
            </div>

            <div class="row g-3 mb-4">
                ${kpiCards.map((card) => `
                    <div class="col-6 col-md-4 col-xl-3">
                        <div class="mh-card kpi-card p-3 h-100">
                            <div class="d-flex align-items-center justify-content-between mb-2">
                                <span class="text-muted small fw-medium">${escapeHtml(card.label)}</span>
                                <span class="kpi-icon" style="background:${card.bg};color:${card.color};">
                                    <i class="bi ${card.icon}"></i>
                                </span>
                            </div>
                            <div class="fs-3 fw-bold text-dark">${Number(card.value) || 0}</div>
                        </div>
                    </div>
                `).join('')}
            </div>

            <div class="row g-3 mb-4">
                <div class="col-12 col-lg-5">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">Tickets Created (Last 7 Days)</h4>
                        <div class="chart-container">
                            <canvas id="chartLast7Days"></canvas>
                        </div>
                    </div>
                </div>
                <div class="col-12 col-md-6 col-lg-3">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">By Status</h4>
                        <div class="chart-container">
                            <canvas id="chartByStatus"></canvas>
                        </div>
                    </div>
                </div>
                <div class="col-12 col-md-6 col-lg-4">
                    <div class="mh-card p-3 h-100">
                        <h4 class="h6 fw-semibold mb-3">By Priority</h4>
                        <div class="chart-container">
                            <canvas id="chartByPriority"></canvas>
                        </div>
                    </div>
                </div>
            </div>

            <div class="mh-card overflow-hidden">
                <div class="px-3 py-3 border-bottom d-flex align-items-center justify-content-between">
                    <h4 class="h6 fw-semibold mb-0">Recent Tickets</h4>
                    <a href="#/tickets" class="small text-decoration-none fw-medium">Manage queue <i class="bi bi-arrow-right"></i></a>
                </div>
                <div class="table-responsive">
                    ${recentTickets.items.length === 0
                        ? renderEmpty('No tickets yet', 'Create your first support ticket to get started.')
                        : `
                            <table class="table table-hover mb-0">
                                <thead>
                                    <tr>
                                        <th>Code</th>
                                        <th>Title</th>
                                        <th>Category</th>
                                        <th>Priority</th>
                                        <th>Status</th>
                                        <th>SLA</th>
                                        <th>Assigned To</th>
                                        <th>Created</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    ${recentTickets.items.map((t) => `
                                        <tr>
                                            <td><a href="#/tickets/${t.id}" class="ticket-code-link">${escapeHtml(t.ticketCode)}</a></td>
                                            <td class="fw-medium">${escapeHtml(t.title)}</td>
                                            <td class="text-muted small">${escapeHtml(t.categoryName)}</td>
                                            <td>${priorityBadge(t.priorityName)}</td>
                                            <td>${statusBadge(t.statusName)}</td>
                                            <td>${slaBadge(t.slaStatus)}</td>
                                            <td class="small">${escapeHtml(t.assignedUserName || 'Unassigned')}</td>
                                            <td class="text-muted small">${escapeHtml(formatDateShort(t.createdAt))}</td>
                                        </tr>
                                    `).join('')}
                                </tbody>
                            </table>
                        `}
                </div>
            </div>
        `;

        const slaBtn = document.getElementById('btnRunSlaSweep');
        if (slaBtn) {
            slaBtn.addEventListener('click', async () => {
                slaBtn.disabled = true;
                try {
                    const res = await apiRequest('/sla/run-escalations', { method: 'POST' });
                    showToast(`SLA sweep complete: ${res.escalatedCount} ticket(s) escalated.`);
                    renderDashboard(container);
                } catch (err) {
                    showToast(err.message || 'SLA check failed.', 'danger');
                    slaBtn.disabled = false;
                }
            });
        }

        renderCharts(charts);
    } catch (error) {
        container.innerHTML = renderError(error.message || 'Failed to load dashboard.');
    }
}

function renderCharts(charts) {
    if (typeof Chart === 'undefined') return;

    const dailyCtx = document.getElementById('chartLast7Days');
    if (dailyCtx) {
        activeCharts.push(new Chart(dailyCtx, {
            type: 'line',
            data: {
                labels: charts.ticketsLast7Days.map((p) => p.dateLabel.slice(5)),
                datasets: [{
                    label: 'Tickets',
                    data: charts.ticketsLast7Days.map((p) => p.ticketCount),
                    borderColor: '#2563eb',
                    backgroundColor: 'rgba(37, 99, 235, 0.14)',
                    fill: true,
                    tension: 0.35,
                    pointRadius: 4,
                    pointBackgroundColor: '#2563eb'
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: {
                    y: { beginAtZero: true, ticks: { precision: 0 } }
                }
            }
        }));
    }

    const statusCtx = document.getElementById('chartByStatus');
    if (statusCtx) {
        activeCharts.push(new Chart(statusCtx, {
            type: 'doughnut',
            data: {
                labels: charts.byStatus.map((s) => s.statusName === 'InProgress' ? 'In Progress' : s.statusName),
                datasets: [{
                    data: charts.byStatus.map((s) => s.ticketCount),
                    backgroundColor: ['#3b82f6', '#f59e0b', '#10b981', '#64748b'],
                    borderWidth: 2,
                    borderColor: '#ffffff'
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                cutout: '62%',
                plugins: {
                    legend: { position: 'bottom', labels: { boxWidth: 12, font: { size: 11 } } }
                }
            }
        }));
    }

    const priorityCtx = document.getElementById('chartByPriority');
    if (priorityCtx) {
        activeCharts.push(new Chart(priorityCtx, {
            type: 'bar',
            data: {
                labels: charts.byPriority.map((p) => p.priorityName),
                datasets: [{
                    label: 'Tickets',
                    data: charts.byPriority.map((p) => p.ticketCount),
                    backgroundColor: ['#94a3b8', '#38bdf8', '#fb923c', '#ef4444'],
                    borderRadius: 6
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: {
                    y: { beginAtZero: true, ticks: { precision: 0 } }
                }
            }
        }));
    }
}
