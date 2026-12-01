import { redirect } from '@sveltejs/kit';
import { resolve } from '$app/paths';
import { CampusFixAPI } from '$lib/api';
import { sessionIdentity, workspaceRedirect } from '$lib/demo-access';
import type { LayoutLoad } from './$types';

export const ssr = false;
export const prerender = false;

export const load: LayoutLoad = async ({ route, url, depends }) => {
	depends('auth:session');
	const pathname = url.pathname;
	const identity = sessionIdentity(await CampusFixAPI.getMe());
	const destination = workspaceRedirect(route.id, identity.role);
	if (destination === '/login') {
		redirect(307, resolve('/login') + '?' + new URLSearchParams({ next: pathname + url.search }));
	}
	if (destination) redirect(307, resolve(destination));
	return identity;
};