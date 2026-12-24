import { setUnauthorizedHandler } from './api.js';
import { clearCurrentUser, fetchSessionUser, getCurrentUser, login, logout, revokeAllSessions } from './auth.js';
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
