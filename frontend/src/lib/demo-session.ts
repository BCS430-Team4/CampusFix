import { goto } from '$app/navigation';
import { resolve } from '$app/paths';
import { CampusFixAPI } from '$lib/api';

export async function logout(notify: (message: string) => void) {
	try {
		await CampusFixAPI.logout();
		await goto(resolve('/login'), { replaceState: true, invalidateAll: true });
	} catch {
		notify('Unable to log out. Please try again.');
	}
}