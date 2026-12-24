import { setUnauthorizedHandler } from './api.js';
import { changePassword, clearCurrentUser, fetchSessionUser, getCurrentUser, login, logout, revokeAllSessions } from './auth.js';
import { renderCategoriesPage } from './categories.js';
import { renderDashboard } from './dashboard.js';
import { renderReportsPage } from './reports.js';
import { renderTicketDetail } from './ticketDetail.js';
import { renderTicketsPage } from './tickets.js';
import { renderUsersPage } from './users.js';
import { getInitials, renderError, showToast } from './utils.js';

const loginView = document.getElementById('loginView');
const appShell = document.getElementById('appShell');
const pageContent = document.getElementById('pageContent');
const pageTitle = document.getElementById('pageTitle');
const sidebar = document.getElementById('sidebar');
const sidebarBackdrop = document.getElementById('sidebarBackdrop');

function closeMobileSidebar() {
    sidebar.classList.remove('open');
    sidebarBackdrop.classList.add('d-none');
}

function openMobileSidebar() {
    sidebar.classList.add('open');
    sidebarBackdrop.classList.remove('d-none');
}

function showLoginScreen(message = '') {
    clearCurrentUser();
    appShell.classList.add('d-none');
    loginView.classList.remove('d-none');
    const errEl = document.getElementById('loginError');
    if (message) {
        errEl.textContent = message;
        errEl.classList.remove('d-none');
    } else {
        errEl.classList.add('d-none');
    }
}

function applyAuthenticatedChrome(user) {
    loginView.classList.add('d-none');
    appShell.classList.remove('d-none');

    document.getElementById('topbarAvatar').textContent = getInitials(user.fullName);
    document.getElementById('topbarUserName').textContent = user.fullName;
    document.getElementById('topbarUserRole').textContent = user.role;
    document.getElementById('profileMenuName').textContent = user.fullName;
    document.getElementById('profileMenuEmail').textContent = user.email;

    const isAdmin = user.role === 'Admin';
    document.querySelectorAll('.admin-only').forEach((el) => {
        el.classList.toggle('d-none', !isAdmin);
    });
}

function setActiveNav(routeKey) {
    document.querySelectorAll('.app-sidebar .nav-link[data-route]').forEach((link) => {
        link.classList.toggle('active', link.dataset.route === routeKey);
    });
}

async function handleRoute() {
    const user = getCurrentUser();
    if (!user) {
        showLoginScreen();
        return;
    }

    closeMobileSidebar();
    const rawHash = window.location.hash || '#/dashboard';
    const path = rawHash.replace(/^#/, '');

    const ticketDetailMatch = path.match(/^\/tickets\/(\d+)$/);
    if (ticketDetailMatch) {
        pageTitle.textContent = 'Ticket Detail';
        setActiveNav('tickets');
        await renderTicketDetail(pageContent, ticketDetailMatch[1]);
        return;
    }

    switch (path) {
        case '/dashboard':
        case '/':
        case '':
            pageTitle.textContent = 'Dashboard';
            setActiveNav('dashboard');
            await renderDashboard(pageContent);
            break;

        case '/tickets':
            pageTitle.textContent = 'Tickets';
            setActiveNav('tickets');
            await renderTicketsPage(pageContent);
            break;

        case '/categories':
            if (user.role !== 'Admin') {
                pageTitle.textContent = 'Access Denied';
                pageContent.innerHTML = renderError('Only administrators can manage categories.');
                return;
            }
            pageTitle.textContent = 'Categories';
            setActiveNav('categories');
            await renderCategoriesPage(pageContent);
            break;

        case '/users':
            if (user.role !== 'Admin') {
                pageTitle.textContent = 'Access Denied';
                pageContent.innerHTML = renderError('Only administrators can manage users.');
                return;
            }
            pageTitle.textContent = 'Users';
            setActiveNav('users');
            await renderUsersPage(pageContent);
            break;

        case '/reports':
            if (user.role !== 'Admin') {
                pageTitle.textContent = 'Access Denied';
                pageContent.innerHTML = renderError('Only administrators can view reports.');
                return;
            }
            pageTitle.textContent = 'Reports';
            setActiveNav('reports');
            await renderReportsPage(pageContent);
            break;

        default:
            window.location.hash = '#/dashboard';
            break;
    }
}

function wireEvents() {
    setUnauthorizedHandler(() => {
        showLoginScreen('Your session has expired. Please sign in again.');
        window.location.hash = '#/login';
    });

    document.getElementById('sidebarToggleBtn').addEventListener('click', openMobileSidebar);
    document.getElementById('sidebarCloseBtn').addEventListener('click', closeMobileSidebar);
    sidebarBackdrop.addEventListener('click', closeMobileSidebar);

    const doLogout = async () => {
        await logout();
        showToast('Signed out successfully.', 'info');
        window.location.hash = '#/login';
        showLoginScreen();
    };

    document.getElementById('sidebarLogoutBtn').addEventListener('click', doLogout);
    document.getElementById('topbarLogoutBtn').addEventListener('click', doLogout);
    document.getElementById('topbarChangePasswordBtn').addEventListener('click', openChangePasswordModal);
    document.getElementById('topbarRevokeAllBtn').addEventListener('click', async () => {
        await revokeAllSessions();
        showToast('All active sessions revoked.', 'info');
        window.location.hash = '#/login';
        showLoginScreen();
    });

    document.querySelectorAll('.demo-fill-btn').forEach((btn) => {
        btn.addEventListener('click', () => {
            document.getElementById('loginEmail').value = btn.dataset.email;
            document.getElementById('loginPassword').value = btn.dataset.pass;
        });
    });

    document.getElementById('loginForm').addEventListener('submit', async (e) => {
        e.preventDefault();
        const email = document.getElementById('loginEmail').value.trim();
        const password = document.getElementById('loginPassword').value;
        const errEl = document.getElementById('loginError');
        const submitBtn = document.getElementById('loginSubmitBtn');
        const spinner = submitBtn.querySelector('.spinner-border');

        errEl.classList.add('d-none');
        submitBtn.disabled = true;
        spinner.classList.remove('d-none');

        try {
            const user = await login(email, password);
            applyAuthenticatedChrome(user);
            showToast(`Welcome back, ${user.fullName}!`);
            if (!window.location.hash || window.location.hash === '#/login') {
                window.location.hash = '#/dashboard';
            }
            await handleRoute();
        } catch (error) {
            errEl.textContent = error.message || 'Sign in failed.';
            errEl.classList.remove('d-none');
        } finally {
            submitBtn.disabled = false;
            spinner.classList.add('d-none');
        }
    });

    window.addEventListener('hashchange', handleRoute);
}

function openChangePasswordModal() {
    const modalHost = document.getElementById('modalHost');
    modalHost.innerHTML = `
        <div class="modal fade" id="changePasswordModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-dialog-centered">
                <div class="modal-content border-0 shadow">
                    <div class="modal-header">
                        <h5 class="modal-title fw-bold"><i class="bi bi-key me-2 text-primary"></i>Change Password</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <form id="changePasswordForm" novalidate>
                        <div class="modal-body">
                            <div id="cpError" class="alert alert-danger d-none py-2 small" role="alert"></div>
                            <div class="mb-3">
                                <label for="cpCurrent" class="form-label small fw-medium">Current Password <span class="text-danger">*</span></label>
                                <div class="input-group">
                                    <input type="password" id="cpCurrent" class="form-control" required autocomplete="current-password">
                                    <button type="button" class="btn btn-outline-secondary btn-toggle-pw" data-target="cpCurrent" aria-label="Show password">
                                        <i class="bi bi-eye"></i>
                                    </button>
                                </div>
                            </div>
                            <div class="mb-3">
                                <label for="cpNew" class="form-label small fw-medium">New Password <span class="text-danger">*</span></label>
                                <div class="input-group">
                                    <input type="password" id="cpNew" class="form-control" minlength="8" maxlength="128" required autocomplete="new-password">
                                    <button type="button" class="btn btn-outline-secondary btn-toggle-pw" data-target="cpNew" aria-label="Show password">
                                        <i class="bi bi-eye"></i>
                                    </button>
                                </div>
                                <div class="form-text">Minimum 8 characters, including at least one letter and one number.</div>
                            </div>
                            <div class="mb-1">
                                <label for="cpConfirm" class="form-label small fw-medium">Confirm New Password <span class="text-danger">*</span></label>
                                <div class="input-group">
                                    <input type="password" id="cpConfirm" class="form-control" minlength="8" maxlength="128" required autocomplete="new-password">
                                    <button type="button" class="btn btn-outline-secondary btn-toggle-pw" data-target="cpConfirm" aria-label="Show password">
                                        <i class="bi bi-eye"></i>
                                    </button>
                                </div>
                            </div>
                        </div>
                        <div class="modal-footer bg-light">
                            <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>
                            <button type="submit" id="cpSubmitBtn" class="btn btn-primary px-4">Update Password</button>
                        </div>
                    </form>
                </div>
            </div>
        </div>
    `;

    const modalEl = document.getElementById('changePasswordModal');
    const modal = new bootstrap.Modal(modalEl);
    modal.show();

    modalEl.querySelectorAll('.btn-toggle-pw').forEach((btn) => {
        btn.addEventListener('click', () => {
            const input = document.getElementById(btn.dataset.target);
            const icon = btn.querySelector('i');
            const isHidden = input.type === 'password';
            input.type = isHidden ? 'text' : 'password';
            icon.className = isHidden ? 'bi bi-eye-slash' : 'bi bi-eye';
        });
    });

    document.getElementById('changePasswordForm').addEventListener('submit', async (e) => {
        e.preventDefault();
        const errBox = document.getElementById('cpError');
        const submitBtn = document.getElementById('cpSubmitBtn');
        errBox.classList.add('d-none');

        const currentPw = document.getElementById('cpCurrent').value;
        const newPw = document.getElementById('cpNew').value;
        const confirmPw = document.getElementById('cpConfirm').value;

        if (!currentPw || !newPw || !confirmPw) {
            errBox.textContent = 'Please complete all password fields.';
            errBox.classList.remove('d-none');
            return;
        }

        if (newPw !== confirmPw) {
            errBox.textContent = 'Password confirmation does not match the new password.';
            errBox.classList.remove('d-none');
            return;
        }

        submitBtn.disabled = true;
        try {
            await changePassword(currentPw, newPw, confirmPw);
            modal.hide();
            showToast('Password updated successfully. Other sessions have been signed out.');
        } catch (error) {
            errBox.textContent = error.message || 'Unable to change password.';
            errBox.classList.remove('d-none');
        } finally {
            submitBtn.disabled = false;
        }
    });
}

async function bootstrapApp() {
    wireEvents();
    const user = await fetchSessionUser();
    if (user) {
        applyAuthenticatedChrome(user);
        if (!window.location.hash || window.location.hash === '#/login') {
            window.location.hash = '#/dashboard';
        }
        await handleRoute();
    } else {
        showLoginScreen();
    }
}

bootstrapApp();
