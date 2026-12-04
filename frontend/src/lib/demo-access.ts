import type { UserProfileDto } from './api/generated';

export const DASHBOARDS = {
	Student: '/student',
	Technician: '/technician',
	Admin: '/admin'
} as const;
export type WorkspaceRole = keyof typeof DASHBOARDS;
// Compatibility with the shared App.PageData declaration.
export type DemoRole = WorkspaceRole;

export function sessionIdentity(profile: UserProfileDto | null) {
	if (!profile) return { profile, role: null, displayName: '', initials: '' };
	const role: WorkspaceRole = profile.roles.includes('Admin') ? 'Admin'
		: profile.roles.includes('Technician') ? 'Technician' : 'Student';
	const fullName = [profile.firstName?.trim(), profile.lastName?.trim()].filter(Boolean).join(' ');
	const displayName = profile.displayName?.trim() || fullName || profile.email || role;
	const initials = displayName.split(/\s+/).slice(0, 2).map((part) => part[0]).join('').toUpperCase();
	return { profile, role, displayName, initials };
}

export function workspaceRole(routeId: string | null): WorkspaceRole | null {
	if (!routeId || ['/', '/login', '/signup', '/request-access', '/reset-password', '/recovery-code'].includes(routeId)) return null;
	const section = routeId.split('/')[1];
	if (section === 'admin') return 'Admin';
	if (section === 'technician') return 'Technician';
	return 'Student';
}

export function workspaceRedirect(routeId: string | null, role: WorkspaceRole | null) {
	const required = workspaceRole(routeId);
	if (required && required !== role) return role ? DASHBOARDS[role] : '/login';
	if (role && (routeId === '/login' || routeId === '/signup')) return DASHBOARDS[role];
	return null;
}

export function nextWorkspace(next: string | null, origin: string) {
	if (!next?.startsWith('/')) return null;
	try {
		const target = new URL(next, origin);
		if (target.origin !== origin || target.pathname.startsWith('//')) return null;
		if (!workspaceRole(target.pathname) && !(target.pathname === '/' && target.hash.startsWith('#/'))) return null;
		return target.pathname + target.search + target.hash;
	} catch {
		return null;
	}
}
